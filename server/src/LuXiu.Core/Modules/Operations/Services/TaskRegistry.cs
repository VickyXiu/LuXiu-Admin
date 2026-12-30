using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Quartz.Impl.Matchers;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>只在启动、计划或租户变更、消息连接恢复时对齐 Quartz 作业。数据库保留配置和执行进度。</summary>
public sealed class TaskRegistry(ISchedulerFactory factory, IServiceScopeFactory scopes, IHostApplicationLifetime lifetime,
    IEnumerable<IConnectionMultiplexer> clients, IConfiguration cfg, ILogger<TaskRegistry> logger) : IDisposable
{
    private const string Prefix = "scheduled:";
    private readonly IConnectionMultiplexer? redis = clients.SingleOrDefault();
    private readonly RedisChannel channel = RedisChannel.Literal(cfg.RequiredText("Redis:Namespace") + ":quartz:changed");
    private readonly string node = Guid.NewGuid().ToString("N");
    private readonly SemaphoreSlim gate = new(1, 1);
    private ChannelMessageQueue? subscription;
    private volatile bool started;

    internal async Task Start(CancellationToken stop)
    {
        if (redis != null)
        {
            subscription = await redis.GetSubscriber().SubscribeAsync(channel);
            subscription.OnMessage(async message =>
            {
                var parts = message.Message.ToString().Split(':');
                if (parts.Length == 2 && parts[0] != node && long.TryParse(parts[1], out var tenant))
                    await Refresh(tenant);
            });
            redis.ConnectionRestored += Reconnected;
        }
        started = true;
        await Reconcile(Store.System, stop);
    }

    internal async Task Stop(CancellationToken stop)
    {
        started = false;
        if (redis != null) redis.ConnectionRestored -= Reconnected;
        if (subscription != null) await subscription.UnsubscribeAsync();
        await gate.WaitAsync(stop);
        gate.Release();
    }

    private void Reconnected(object? sender, ConnectionFailedEventArgs e) => _ = Refresh(Store.System);

    internal void Changed(long tenant)
    {
        if (!started) return;
        Refresh(tenant).GetAwaiter().GetResult();
        if (redis == null) return;
        try { redis.GetSubscriber().Publish(channel, $"{node}:{tenant}"); }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Could not notify peer schedulers about domain {TenantId} ({ErrorType})", tenant, ex.GetType().Name);
        }
    }

    private async Task Refresh(long tenant)
    {
        if (!started) return;
        try { await Reconcile(tenant, lifetime.ApplicationStopping).ConfigureAwait(false); }
        catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested) { }
        catch (Exception e) { logger.LogError("Could not apply schedules in domain {TenantId} ({ErrorType})", tenant, e.GetType().Name); }
    }

    internal async Task Reconcile(long tenant, CancellationToken stop)
    {
        await gate.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            var scheduler = await factory.GetScheduler(stop).ConfigureAwait(false);
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            var current = tenant == Store.System
                ? db.ActiveWorkspaces().ToArray()
                : db.Main.Rows<Tenant>().Where(t => t.Id == tenant).ToList().Where(Enabled).Cast<IWorkspace>().ToArray();
            var obsolete = (await scheduler.GetJobKeys(tenant == Store.System
                ? GroupMatcher<JobKey>.GroupStartsWith(Prefix)
                : GroupMatcher<JobKey>.GroupEquals(Prefix + tenant), stop)).ToHashSet();
            foreach (var workspace in current)
            {
                stop.ThrowIfCancellationRequested();
                try
                {
                    using var context = db.Enter(db.For(workspace));
                    var services = scope.ServiceProvider;
                    var operations = services.GetRequiredService<Operations>();
                    var zone = services.GetRequiredService<RuntimeSettings>().Zone;
                    foreach (var task in TaskProgress.Read(db.Context).Where(t => t.Status == 1 && ScheduledTaskSeed.Known(t.Code)))
                    {
                        if (task.Code == ScheduledTaskSeed.Archive && !services.GetRequiredService<LogArchives>().Settings.AutoArchiveEnabled)
                            continue;
                        var key = new JobKey(task.Code, Prefix + workspace.Id);
                        var plan = new Plan(workspace.Id, task.Id, task.OverrideId ?? task.Id, task.Version, zone.Id);
                        if (obsolete.Remove(key) && (await scheduler.GetJobDetail(key, stop))?.JobDataMap[nameof(Plan)] is Plan previous &&
                            previous == plan) continue;
                        var job = JobBuilder.Create<PlanJob>().WithIdentity(key)
                            .UsingJobData(new JobDataMap { [nameof(Plan)] = plan }).Build();
                        var due = operations.Due(task) ?? task.NextRunAt ?? DateTime.UtcNow;
                        await scheduler.ScheduleJob(job, [TaskSchedule.Trigger(task, zone, key, due)], true, stop);
                    }
                }
                catch (Exception e) when (workspace.Id != Store.System && !stop.IsCancellationRequested)
                {
                    // 某个独立库暂时不可用时保留它原来的计划，其他租户和宿主继续启动。
                    obsolete.RemoveWhere(k => k.Group == Prefix + workspace.Id);
                    logger.LogError("Cannot load jobs for domain {TenantId} ({ErrorType})", workspace.Id, e.GetType().Name);
                }
            }
            if (obsolete.Count > 0) await scheduler.DeleteJobs(obsolete.ToArray(), stop);
        }
        finally { gate.Release(); }
    }

    internal async Task<ScheduledTask> Submit(long owner, long id, long? retry, CancellationToken stop)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, lifetime.ApplicationStopping);
        var scheduler = await factory.GetScheduler(linked.Token);
        var request = new Command(owner, id, retry, linked.Token);
        var job = JobBuilder.Create<ManualJob>().WithIdentity(Guid.NewGuid().ToString("N"), "manual")
            .UsingJobData(new JobDataMap { [nameof(Command)] = request }).Build();
        await scheduler.ScheduleJob(job, TriggerBuilder.Create().StartNow().Build(), linked.Token);
        return await request.Result.Task.WaitAsync(linked.Token);
    }

    /// <inheritdoc/>
    public void Dispose() => gate.Dispose();

    private sealed record Plan(long Owner, long Id, long Definition, int Version, string Zone);
    private sealed record Command(long Owner, long Id, long? Retry, CancellationToken Stop)
    {
        internal TaskCompletionSource<ScheduledTask> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class PlanJob(Database db, Operations tasks) : IJob
    {
        public Task Execute(IJobExecutionContext context)
        {
            var plan = (Plan)context.MergedJobDataMap[nameof(Plan)];
            var tenant = db.Workspace(plan.Owner);
            if (!Enabled(tenant)) return Task.CompletedTask;
            db.SelectTenant(tenant);
            tasks.Fire(plan.Id, plan.Definition, plan.Version, context.NextFireTimeUtc?.UtcDateTime, context.CancellationToken);
            return Task.CompletedTask;
        }
    }

    private sealed class ManualJob(Database db, Operations tasks) : IJob
    {
        public Task Execute(IJobExecutionContext context)
        {
            var request = (Command)context.MergedJobDataMap[nameof(Command)];
            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, request.Stop);
                var tenant = db.Workspace(request.Owner);
                if (!Enabled(tenant)) throw Fault.Denied();
                db.SelectTenant(tenant);
                request.Result.TrySetResult(request.Retry is long retry
                    ? tasks.Retry(request.Id, retry, linked.Token)
                    : tasks.Trigger(request.Id, linked.Token));
            }
            catch (Exception ex) { request.Result.TrySetException(ex); }
            return Task.CompletedTask;
        }
    }
}

/// <summary>在 Quartz 开始工作后加载全局及有效企业计划，停机前解除订阅。</summary>
public sealed class TaskPlanHost(TaskRegistry registry) : IHostedService
{
    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken) => registry.Start(cancellationToken);
    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => registry.Stop(cancellationToken);
}
