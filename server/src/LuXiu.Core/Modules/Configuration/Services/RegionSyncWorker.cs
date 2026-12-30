using Quartz;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Yitter.IdGenerator;

namespace LuXiu.Core;

/// <summary>按租户持有同步租约，后台使用独立作用域，不保留请求上下文。</summary>
public sealed class RegionSyncWorker(IServiceScopeFactory scopes, IDistributedLock locks, BusinessCache cache,
    ILogger<RegionSyncWorker> logger, ISchedulerFactory factory, IHostApplicationLifetime lifetime)
{
    private sealed record Snapshot(RegionSyncStatus State, string? Error = null);
    private sealed record Job(long TenantId, Actor Actor, string Account, string TraceId, ILockLease Lease,
        RegionSyncStatus Initial, CancellationTokenRegistration Pending);

    private static string Resource(long id) => $"regions:amap:{id}";
    private string Key(long id) => cache.Key(id, "regions:amap");
    private Snapshot Read(long id) => cache.State<Snapshot>(Key(id)) ?? new(new());
    private void Write(long id, Snapshot snapshot) => cache.SaveState(Key(id), snapshot);

    internal RegionSyncStatus Start(Access access, int level, string[] provinces, string traceId)
    {
        var id = access.Tenant.Id;
        var lease = locks.TryAcquire(Resource(id)) ?? throw new Fault(ErrorCodes.RegionAmapBusy);
        var initial = new RegionSyncStatus { Status = "RUNNING", MaxLevel = level, StartedAt = DateTime.UtcNow, ProvinceCodes = provinces, TotalBatches = 1 };
        var stop = lifetime.ApplicationStopping;
        var pending = stop.Register(lease.Dispose);
        try
        {
            stop.ThrowIfCancellationRequested();
            var origin = access.Origin;
            var job = new Job(id, new Actor(origin.Id, origin.RealName), origin.Account, traceId, lease, initial, pending);
            var detail = JobBuilder.Create<SyncJob>().WithIdentity(Guid.NewGuid().ToString("N"), "region-sync")
                .UsingJobData(new JobDataMap { [nameof(Job)] = job }).Build();
            Write(id, new(initial));
            var scheduler = factory.GetScheduler(stop).GetAwaiter().GetResult();
            scheduler.ScheduleJob(detail, TriggerBuilder.Create().StartNow().Build(), stop).GetAwaiter().GetResult();
            return initial;
        }
        catch
        {
            pending.Dispose();
            lease.Dispose();
            Write(id, new(initial with { Status = "FAILED", FinishedAt = DateTime.UtcNow }, ErrorCodes.RegionAmapFailed));
            throw;
        }
    }

    internal RegionSyncStatus Status(long id, IErrorMessageLocalizer localizer, string language)
    {
        var snapshot = Read(id);
        // 异常停机后租约会到期。再次获得租约并复查状态，避免永久显示运行中。
        if (snapshot.State.Status == "RUNNING" && snapshot.State.StartedAt < DateTime.UtcNow.AddMinutes(-1))
        {
            using var probe = locks.TryAcquire(Resource(id));
            if (probe != null)
            {
                snapshot = Read(id);
                if (snapshot.State.Status == "RUNNING")
                {
                    snapshot = new(snapshot.State with { Status = "FAILED", FinishedAt = DateTime.UtcNow }, ErrorCodes.RegionAmapFailed);
                    Write(id, snapshot);
                }
            }
        }
        return snapshot.Error == null ? snapshot.State : snapshot.State with
        {
            ErrorMessage = localizer.Localize(snapshot.Error, language, new Dictionary<string, object>())
        };
    }

    private sealed class SyncJob(RegionSyncWorker worker, IHostApplicationLifetime lifetime) : IJob
    {
        public async Task Execute(IJobExecutionContext context)
        {
            var job = (Job)context.MergedJobDataMap[nameof(Job)];
            using var lease = job.Lease;
            // 领取前由宿主在停机时释放，领取后由作业负责释放。
            job.Pending.Dispose();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, lifetime.ApplicationStopping);
            await worker.ExecuteJob(job, stop.Token);
        }
    }

    private async Task ExecuteJob(Job job, CancellationToken stopping)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(job.Lease.Lost, stopping);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var state = job.Initial;
        void Audit(RegionSyncStatus result, string? error = null)
        {
            var status = error == null ? 200 : ErrorCatalog.All[error].Status;
            db.Context.Db.Insertable(new AuditLog
            {
                Id = YitIdHelper.NextId(), TenantId = job.TenantId, TargetTenantId = job.TenantId,
                OperatorId = job.Actor.Id, OperatorAccount = job.Account, Action = "REGION_AMAP_SYNC",
                Resource = "Regions", RequestPath = "/api/v1/regions/sync-amap", HttpMethod = "POST",
                TraceId = job.TraceId, CreatedAt = DateTime.UtcNow, InstanceId = Operations.Node,
                LogType = "OPERATION", StatusCode = status, DurationMs = (int)(DateTime.UtcNow - job.Initial.StartedAt!.Value).TotalMilliseconds,
                Detail = JsonSerializer.Serialize(new { result.Status, result.MaxLevel, result.ProvinceCodes, result.CreatedCount,
                    result.UpdatedCount, result.UnchangedCount, result.TotalCount, error }, JsonSerializerOptions.Web)
            }).ExecuteCommand();
        }

        string? failure = null;
        try
        {
            db.SelectTenant(db.Workspace(job.TenantId));
            db.Context.Actor = job.Actor;
            var sync = scope.ServiceProvider.GetRequiredService<RegionSync>();
            state = await sync.Run(state, next =>
            {
                linked.Token.ThrowIfCancellationRequested();
                state = next;
                Write(job.TenantId, new(state));
            }, done => Audit(done), linked.Token);
        }
        catch (Exception ex)
        {
            failure = ex is Fault f ? f.Code : ErrorCodes.RegionAmapFailed;
            state = state with { Status = "FAILED", FinishedAt = DateTime.UtcNow, CreatedCount = 0, UpdatedCount = 0, UnchangedCount = 0 };
            logger.LogWarning("Region sync for tenant {Tenant} failed ({Code}, {Type})", job.TenantId, failure, ex.GetType().Name);
            if (db.Context.Owner == job.TenantId)
            {
                try { Audit(state, failure); }
                catch (Exception) { logger.LogError("Region sync audit unavailable for tenant {Tenant}", job.TenantId); }
            }
        }
        if (!job.Lease.Lost.IsCancellationRequested) Write(job.TenantId, new(state, failure));
    }
}
