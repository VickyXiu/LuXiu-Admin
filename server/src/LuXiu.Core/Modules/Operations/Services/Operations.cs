using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>运行监控和白名单任务调度。</summary>
public sealed partial class Operations(Database db, INoticeSchedule scheduler, IApprovalSchedule approvals, TenantExpiry expiry, ExpiryReminders reminders, ISessions sessions,
    IEnumerable<IConnectionMultiplexer> connections, TimeProvider clock, IDistributedLock locks, LogArchives archives, RuntimeSettings settings, LocalFiles localFiles, TenantFiles files, IHostJobs jobs,
    ISchemaPlan schema, ILogger<Operations> logger)
{
    private Store Main => db.Context;

    /// <summary>汇总主机与依赖运行指标。</summary>
    public OpsOverview Overview()
    {
        using var process = Process.GetCurrentProcess();
        var start = process.StartTime.ToUniversalTime();
        bool healthy;
        try { healthy = Main.Db.Ado.GetInt("SELECT 1") == 1; }
        catch { healthy = false; }
        double? latency = null;
        bool memory = sessions is MemorySessions;
        if (!memory)
        {
            try { latency = connections.Single().GetDatabase().Ping().TotalMilliseconds; }
            catch (RedisException) { }
        }
        return new(RuntimeInformation.FrameworkDescription, Environment.MachineName, start, (DateTime.UtcNow - start).TotalSeconds,
            process.WorkingSet64, GC.GetTotalMemory(false), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
            healthy, memory ? "InMemory" : "Redis", memory || latency != null, latency);
    }

    /// <summary>分页查询任务。</summary>
    public Page<ScheduledTask> Tasks(Query q) => q.Memory(TaskProgress.Read(Main)
        .Where(t => (!q.Status.HasValue || t.Status == q.Status) &&
            (q.Text == "" || t.Name.Contains(q.Text) || t.Code.Contains(q.Text))), "id");

    private ScheduledTask FindTask(long id) => TaskProgress.Read(Main).SingleOrDefault(t => t.Id == id) ?? throw Fault.Missing();

    internal ScheduledTask Reset(long id) => Main.Atomic(() =>
    {
        var task = FindTask(id);
        Main.Reset(task);
        if (task.Code == ScheduledTaskSeed.Approval) settings.RestoreApprovalInterval(task.CronExpression);
        if (task.Code == ScheduledTaskSeed.Archive && archives.Settings is { IsOverridden: true } policy)
            Main.Reset(policy);
        return FindTask(id);
    });

    /// <summary>按任务标识调整启停状态。</summary>
    public ScheduledTask SetStatus(long id, TaskStatusInput input)
    {
        var task = FindTask(id);
        if (task.LastStatus == "RUNNING" && task.LastRunAt > clock.GetUtcNow().UtcDateTime.AddMinutes(-10))
            throw new Fault(ErrorCodes.TaskRunning);
        task.Status = input.Status is 1 or 2 or 3 ? input.Status : throw new Fault(ErrorCodes.TaskScheduleInvalid);
        task.NextRunAt = task.Status == 1 ? Next(task) : null;
        return Main.SaveSetting(task, input.Version);
    }

    /// <summary>检查并执行到期任务。</summary>
    public void Poll(CancellationToken cancellation, bool checkArchive = true)
    {
        foreach (var tenant in db.ActiveWorkspaces().OrderBy(t => t.Id == Store.System))
        {
            cancellation.ThrowIfCancellationRequested();
            try { db.InTenant(tenant, () => PollCurrent(cancellation, checkArchive)); }
            catch (Exception error) when (!cancellation.IsCancellationRequested)
            {
                // 单个独立库不可用时，其他租户和系统任务仍需调度。日志不包含连接信息。
                logger.LogError("Task polling failed in domain {TenantId} ({ErrorType})", tenant.Id, error.GetType().Name);
            }
        }
    }

    private void PollCurrent(CancellationToken cancellation, bool checkArchive)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var task in TaskProgress.Read(Main).Where(x => x.Status == 1))
        {
            if (!ScheduledTaskSeed.Known(task.Code)) continue;
            try
            {
                var due = Due(task);
                if (due > now) continue;
                if (task.Code == ScheduledTaskSeed.Archive)
                {
                    var policy = archives.Settings;
                    if (!policy.AutoArchiveEnabled || (!checkArchive && policy.RunAt != null)) continue;
                }
                if (due.HasValue && task.MisfirePolicy is "IGNORE" or "SKIP" && TaskSchedule.Next(task.CronExpression, due.Value, Zone) <= now)
                {
                    task.NextRunAt = Next(task);
                    TaskProgress.Record(Main, task);
                    continue;
                }
                Execute(task, "SCHEDULED", cancellation);
            }
            catch (Fault fault) when (fault.Code == ErrorCodes.TaskRunning && !cancellation.IsCancellationRequested)
            {
                // 其他实例已获得执行权，竞争记录由 Execute 写入。
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested)
            {
                logger.LogError("Task {TaskCode} failed in domain {TenantId} ({ErrorType})",
                    task.Code, Main.Owner, error.GetType().Name);
            }
        }
    }

    private DateTime? Due(ScheduledTask task)
    {
        // 首次调度、重新启用或修改计划后，先遵循管理员设定的下次时间。
        if (!task.InstanceLocal || task.LastRunAt == null || task.UpdatedAt > task.LastRunAt)
            return task.NextRunAt;

        // 主表汇总最近一次执行。各节点按自己的执行历史计时，抢锁失败不算一次执行。
        var last = Main.Rows<ScheduledTaskLog>().Where(l => l.TaskId == task.Id && l.NodeId == Node &&
            l.Status != "SKIPPED_LOCKED").OrderByDescending(l => l.StartedAt).First();
        return last == null ? null : TaskSchedule.Next(task.CronExpression, last.StartedAt, Zone);
    }

    private TimeZoneInfo Zone => settings.Zone;
    private DateTime Next(ScheduledTask task) => TaskSchedule.Next(task.CronExpression, clock.GetUtcNow().UtcDateTime, Zone);

    internal ScheduledTask Schedule(long id, ScheduleInput input)
    {
        if ((input.IntervalMs == null) == string.IsNullOrWhiteSpace(input.CronExpression) ||
            input.IntervalMs is < 1000 or > 86400000 || input.MisfirePolicy is not ("DEFAULT" or "IGNORE" or "SKIP" or "FIRE_ONCE")) throw new Fault(ErrorCodes.TaskScheduleInvalid);
        var task = FindTask(id);
        if (task.LastStatus == "RUNNING" && task.LastRunAt > clock.GetUtcNow().UtcDateTime.AddMinutes(-10)) throw new Fault(ErrorCodes.TaskRunning);
        task.CronExpression = input.IntervalMs is int ms ? $"{ms}ms" : Required(input.CronExpression, 120);
        if (!input.IntervalMs.HasValue && task.CronExpression.EndsWith("ms")) throw new Fault(ErrorCodes.TaskScheduleInvalid);
        task.MisfirePolicy = input.MisfirePolicy;
        task.Remark = Optional(input.Remark, 500);
        var next = Next(task);
        task.NextRunAt = task.Status == 1 ? next : null;
        return Main.Atomic(() =>
        {
            if (task.Code == ScheduledTaskSeed.Archive)
            {
                var row = archives.Settings;
                row.RunAt = null; // 调度表达式已取代每日固定时刻
                Main.SaveSetting(row, row.Version);
            }
            return Main.SaveSetting(task, input.Version);
        });
    }

    private static ScheduledTaskLog ArchivedExecution(LogArchive item)
    {
        var result = JsonSerializer.Deserialize<ScheduledTaskLog>(item.Payload, JsonSerializerOptions.Web)!;
        result.Source = "ARCHIVE";
        return result;
    }

    internal ScheduledTaskLog Execution(long id, long logId)
    {
        FindTask(id);
        var entry = FindExecution(id, logId);
        LogTenantNames.Fill(db.Main, [entry]);
        return entry;
    }

    internal ScheduledTaskLog FindExecution(long id, long logId)
    {
        var live = Main.Rows<ScheduledTaskLog>().First(x => x.TaskId == id && x.Id == logId);
        if (live != null) return live;
        var archive = Main.Rows<LogArchive>().First(a => a.Id == logId && a.LogType == "TASK") ?? throw Fault.Missing();
        var old = ArchivedExecution(archive);
        return old.TaskId == id ? old : throw Fault.Missing();
    }

    internal ScheduledTask Retry(long id, long logId, CancellationToken stop)
    {
        var task = FindTask(id);
        var row = FindExecution(id, logId);
        if (task.Code != ScheduledTaskSeed.Replay || row.TaskCode != task.Code || row.NodeId != Node ||
            row.Status != "FAILED" || row.RetryOfId.HasValue || row.RetriedById.HasValue)
            throw new Fault(ErrorCodes.TaskRetryDenied);
        return Execute(task, "MANUAL_RETRY", stop, logId);
    }

    /// <summary>按任务分页查询执行历史，默认从最近一次开始。</summary>
    public Page<ScheduledTaskLog> Logs(long id, Query query)
    {
        var page = ReadLogs(id, query);
        LogTenantNames.Fill(db.Main, page.Items);
        return page;
    }

    private Page<ScheduledTaskLog> ReadLogs(long id, Query query)
    {
        FindTask(id);
        query.SortOrder ??= "desc";
        var logs = Main.Rows<ScheduledTaskLog>().Where(x => x.TaskId == id);
        if (query is ExecutionQuery q)
        {
            if (q.From > q.To || q.Source is not (null or "" or "LIVE" or "ARCHIVE" or "ALL"))
                throw new Fault(ErrorCodes.AuditFilterInvalid);
            logs = logs.WhereIF(!string.IsNullOrEmpty(q.Result), x => x.Status == q.Result)
                .WhereIF(!string.IsNullOrEmpty(q.TriggerType), x => x.TriggerType == q.TriggerType)
                .WhereIF(!string.IsNullOrEmpty(q.NodeId), x => x.NodeId == q.NodeId)
                .WhereIF(q.Text != "", x => x.TraceId.Contains(q.Text) || x.Message.Contains(q.Text));
            if (q.From.HasValue) logs = logs.Where(x => x.StartedAt >= q.From.Value.UtcDateTime);
            if (q.To.HasValue) logs = logs.Where(x => x.StartedAt <= q.To.Value.UtcDateTime);
            if (q.Source is "ARCHIVE" or "ALL")
            {
                var archived = Main.Rows<LogArchive>().Where(a => a.LogType == "TASK").ToList().Select(ArchivedExecution)
                    .Where(l => l.TaskId == id && (string.IsNullOrEmpty(q.Result) || l.Status == q.Result)
                        && (string.IsNullOrEmpty(q.NodeId) || l.NodeId == q.NodeId)
                        && (string.IsNullOrEmpty(q.TriggerType) || l.TriggerType == q.TriggerType)
                        && (q.Text == "" || l.TraceId.Contains(q.Text) || l.Message.Contains(q.Text))
                        && (q.From == null || l.StartedAt >= q.From.Value.UtcDateTime)
                        && (q.To == null || l.StartedAt <= q.To.Value.UtcDateTime));
                var combined = q.Source == "ALL" ? logs.ToList().Concat(archived) : archived;
                return q.Slice((q.SortOrder == "asc" ? combined.OrderBy(l => l.StartedAt)
                    : combined.OrderByDescending(l => l.StartedAt)).ToList());
            }
        }
        return query.Read(logs, "startedAt");
    }

    /// <summary>立即执行指定任务。</summary>
    public ScheduledTask Trigger(long id, CancellationToken cancellation) => Execute(FindTask(id), "MANUAL", cancellation);

    /// <summary>本实例标识。</summary>
    public static readonly string Node = $"{Environment.MachineName}-{Environment.ProcessId}";
    private ScheduledTask Execute(ScheduledTask task, string trigger, CancellationToken cancellation, long? retryOf = null) =>
        db.RunAsSystem(() =>
        {
            if (!ScheduledTaskSeed.Known(task.Code)) throw new Fault(ErrorCodes.TaskUnsupported);
            if (task.Status == 3) throw new Fault(ErrorCodes.TaskDisabled);
            var local = task.InstanceLocal;
            var start = Stopwatch.GetTimestamp();
            var startedAt = clock.GetUtcNow();
            // 集群与本机 Cron 共用同一开始秒，避免 MySQL 将主表和历史的亚秒时间进位到下一触发点。
            if (task.IntervalMs == null)
                startedAt = DateTimeOffset.FromUnixTimeSeconds(startedAt.ToUnixTimeSeconds());
            var log = new ScheduledTaskLog
            {
                Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = Main.Owner, TaskId = task.Id, TaskCode = task.Code, NodeId = Node,
                TriggerType = trigger, Status = "FAILED", StartedAt = startedAt.UtcDateTime,
                TraceId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N")
            };
            ScheduledTask? localRun = null;
            ILockLease? lease = null;
            try
            {
                lease = locks.TryAcquire("task:" + Main.Owner + ":" + task.Code + (local ? ":" + Node : "")) ?? throw new Fault(ErrorCodes.TaskRunning);
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lease.Lost);
                if (task.Code == ScheduledTaskSeed.Archive)
                    stop.CancelAfter(TimeSpan.FromSeconds(settings.Number("log_archive.max_run_seconds")));
                // 轮询和抢锁之间可能已有其他节点完成或暂停此任务，不能使用旧快照。
                var fresh = FindTask(task.Id);
                if (fresh.Version != task.Version || trigger == "SCHEDULED" &&
                    (fresh.Status != 1 || Due(fresh) > startedAt.UtcDateTime))
                    throw new Fault(ErrorCodes.TaskRunning);
                if (retryOf is long origin)
                {
                    if (Main.Db.Updateable<ScheduledTaskLog>().SetColumns(x => x.RetriedById == log.Id)
                        .Where(x => x.Id == origin && x.TaskId == task.Id && x.RetriedById == null).ExecuteCommand() != 1)
                    {
                        var archive = Main.Rows<LogArchive>().First(a => a.Id == origin && a.LogType == "TASK");
                        if (archive == null) throw new Fault(ErrorCodes.TaskRetryDenied);
                        var original = ArchivedExecution(archive);
                        if (original.TaskId != task.Id || original.RetriedById.HasValue) throw new Fault(ErrorCodes.TaskRetryDenied);
                        original.RetriedById = log.Id;
                        var changed = JsonSerializer.Serialize(original, JsonSerializerOptions.Web);
                        if (Main.Db.Updateable<LogArchive>().SetColumns(a => a.Payload == changed)
                            .Where(a => a.Id == origin && a.Payload == archive.Payload).ExecuteCommand() != 1)
                            throw new Fault(ErrorCodes.TaskRetryDenied);
                    }
                    log.RetryOfId = origin;
                }
                if (local) localRun = fresh;
                var result = Run(fresh, stop.Token, log.StartedAt);
                log.Status = "SUCCESS";
                log.Message = result.LastMessage;
                return result;
            }
            catch (Exception ex)
            {
                log.Message = ex is Fault fault ? fault.Code : ErrorCodes.InternalError;
                if (log.Message == ErrorCodes.TaskRunning) log.Status = "SKIPPED_LOCKED";
                throw;
            }
            finally
            {
                using var heldLease = lease;
                log.DurationMs = (int)Math.Min(int.MaxValue, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                log.FinishedAt = clock.GetUtcNow().UtcDateTime;
                if (localRun != null) RecordLocalRun(localRun, log);
                else Main.Db.Insertable(log).ExecuteCommand();
                Main.Db.Insertable(new AuditLog
                {
                    Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = Main.Owner, TraceId = log.TraceId, CreatedAt = log.FinishedAt,
                    InstanceId = Node, LogType = "RUNTIME", Resource = task.Code, Action = trigger, DurationMs = log.DurationMs,
                    Detail = log.Status, StatusCode = log.Status switch { "SUCCESS" => 200, "SKIPPED_LOCKED" => 409, _ => 500 }
                }).ExecuteCommand();
            }
        });

    // 同一事务发布本机历史与集群最近运行摘要。较早的慢任务不能覆盖新结果，执行期间改过的计划保留其下次时间。
    private void RecordLocalRun(ScheduledTask task, ScheduledTaskLog log)
    {
        task.LastDurationMs = log.DurationMs;
        Main.Atomic(() =>
        {
            Main.Db.Updateable<ScheduledTask>().SetColumns(t => new ScheduledTask
            {
                LastRunAt = log.StartedAt, LastDurationMs = log.DurationMs, LastStatus = task.LastStatus,
                LastMessage = task.LastMessage, NextRunAt = SqlFunc.IIF(t.Version == task.Version, task.NextRunAt, t.NextRunAt)
            }).Where(t => t.Id == task.Id && t.TenantId == task.TenantId && !t.IsDeleted &&
                (t.LastRunAt == null || t.LastRunAt <= log.StartedAt)).ExecuteCommand();
            return Main.Db.Insertable(log).ExecuteCommand();
        });
    }

    private ScheduledTask Run(ScheduledTask task, CancellationToken cancellation, DateTime now)
    {
        if (!task.InstanceLocal && task.LastStatus == "RUNNING" && task.LastRunAt > now.AddMinutes(-10))
            throw new Fault(ErrorCodes.TaskRunning);
        task.LastRunAt = now;
        task.LastStatus = "RUNNING";
        task.NextRunAt = task.Status == 1 ? TaskSchedule.Next(task.CronExpression, now, Zone) : null;
        if (!task.InstanceLocal) TaskProgress.Record(Main, task);
        var started = Stopwatch.GetTimestamp();
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (task.Code == ScheduledTaskSeed.Purge)
            {
                localFiles.Purge(Main.Owner, now);
                files.PurgeDue(Main, now, cancellation);
            }
            if (Main.Owner == Store.System && task.Code == ScheduledTaskSeed.Expiry) reminders.Run(cancellation);
            if (Main.Owner == Store.System && task.Code == ScheduledTaskSeed.Replay) jobs.Replay(cancellation);
            if (task.Code == ScheduledTaskSeed.Mail) jobs.Deliver(cancellation).GetAwaiter().GetResult();
            if (Main.Owner == Store.System && task.Code == ScheduledTaskSeed.Presence) Heartbeat();
            if (task.Code == ScheduledTaskSeed.Revoke)
                foreach (var tenant in db.ActiveWorkspaces())
                {
                    cancellation.ThrowIfCancellationRequested();
                    var store = db.For(tenant);
                    store.Db.Deleteable<OpenRequest>().Where(x => x.TenantId == tenant.Id &&
                        x.ExpiresAt <= now).ExecuteCommand();
                    foreach (var app in store.Rows<OpenApiApp>().Where(a => a.Status == 1 && a.ExpireTime <= now).ToList())
                    {
                        app.Status = 2;
                        store.Save(app, app.Version);
                    }
                }
            if (task.Code == ScheduledTaskSeed.Approval && db.RunAsSystem(() => approvals.Run(cancellation)) > 0)
                throw new Fault(ErrorCodes.InternalError);
            if (task.Code == ScheduledTaskSeed.Notices && scheduler.Run(cancellation) > 0) throw new Fault(ErrorCodes.InternalError);
            task.LastMessage = task.Code switch
            {
                ScheduledTaskSeed.Expiry when Main.Owner == Store.System => JsonSerializer.Serialize(expiry.Summary(Main), JsonSerializerOptions.Web),
                ScheduledTaskSeed.Archive => JsonSerializer.Serialize(archives.Run(cancellation), JsonSerializerOptions.Web),
                _ => "OK"
            };
            cancellation.ThrowIfCancellationRequested();
            task.LastStatus = "SUCCESS";
        }
        catch
        {
            task.LastStatus = "ERROR";
            task.LastMessage = ErrorCodes.InternalError;
            throw;
        }
        finally
        {
            if (!task.InstanceLocal)
            {
                task.LastDurationMs = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                TaskProgress.Record(Main, task);
            }
        }
        return task;
    }

    internal Page<ScheduledTask> Tasks(Query query, bool english)
    {
        var page = Tasks(query);
        if (english)
            foreach (var task in page.Items) Display(task, true);
        return page;
    }

    internal static ScheduledTask Display(ScheduledTask task, bool english)
    {
        if (english) task.Name = BuiltInLabels.TaskName(task);
        return task;
    }
}
