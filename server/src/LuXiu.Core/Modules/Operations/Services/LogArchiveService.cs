namespace LuXiu.Core;

/// <summary>将到期记录按原始标识分批迁入归档表，批次写入与在线清理使用同一事务。</summary>
public sealed class LogArchiveService(Database db, TimeProvider clock, RuntimeSettingService settings)
{
    private Store Store => db.Context;
    internal LogArchiveSetting Settings
    {
        get
        {
            var settings = Store.Effective<LogArchiveSetting>().Single();
            if (Store.Owner != Store.System)
            {
                var id = Task.Id;
                settings.LastArchivedAt = Store.Rows<TaskProgress>().First(p => p.TaskId == id)?.LastArchivedAt;
            }
            return settings;
        }
    }
    internal ScheduledTask Task => TaskProgress.Read(Store).Single(x => x.Code == ScheduledTaskSeed.Archive);

    internal LogArchiveSetting Reset() => Store.Atomic(() =>
    {
        Store.Reset(Settings);
        if (Task is { IsOverridden: true } task) Store.Reset(task);
        return Settings;
    });

    internal LogArchiveSetting Save(ArchiveInput input)
    {
        ArchivePolicy.Validate(input);
        var row = Settings;
        row.AuditRetentionDays = Present(input.AuditRetentionDays);
        row.RuntimeRetentionDays = Present(input.RuntimeRetentionDays);
        row.AutoArchiveEnabled = Present(input.AutoArchiveEnabled);
        if (input.OpenApiRetentionDays is < 1 or > 3650 || input.TaskRetentionDays is < 1 or > 3650)
            throw new Fault(ErrorCodes.ArchiveInvalid);
        row.OpenApiRetentionDays = Present(input.OpenApiRetentionDays);
        row.TaskRetentionDays = Present(input.TaskRetentionDays);
        row.AuditEnabled = Present(input.AuditEnabled);
        row.RuntimeEnabled = Present(input.RuntimeEnabled);
        row.OpenApiEnabled = Present(input.OpenApiEnabled);
        row.TaskEnabled = Present(input.TaskEnabled);
        return Store.Atomic(() =>
        {
            // 留空只修改保留策略，不改写现行每日时刻或自定义调度。
            var value = input.RunAt;
            if (!string.IsNullOrWhiteSpace(value) && value != row.RunAt)
            {
                if (!TimeOnly.TryParseExact(value, "HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var at)) throw new Fault(ErrorCodes.ArchiveInvalid);
                row.RunAt = value;
                var task = Task;
                task.CronExpression = $"0 {at.Minute} {at.Hour} * * *";
                task.NextRunAt = task.Status == 1 ? TaskSchedule.Next(task.CronExpression, clock.GetUtcNow().UtcDateTime, settings.Zone) : null;
                Store.SaveSetting(task, task.Version);
            }
            return Store.SaveSetting(row, input.Version);
        });
    }

    internal ArchiveSummary Run(CancellationToken stop)
    {
        var setting = Settings;
        var now = clock.GetUtcNow().UtcDateTime;
        var audit = setting.AuditEnabled == false ? DateTime.MinValue : now.AddDays(-setting.AuditRetentionDays);
        var runtime = setting.RuntimeEnabled == false ? DateTime.MinValue : now.AddDays(-setting.RuntimeRetentionDays);
        int batchSize = settings.Number("log_archive.batch_size");
        int auditCount = 0, runtimeCount = 0;
        while (true)
        {
            stop.ThrowIfCancellationRequested();
            var batch = Store.Rows<AuditLog>().Where(x =>
                (x.CreatedAt < runtime && (x.LogType == "RUNTIME" || (x.LogType == null && x.StatusCode >= 500))) ||
                (x.CreatedAt < audit && ((x.LogType != null && x.LogType != "RUNTIME") || (x.LogType == null && x.StatusCode < 500))))
                .OrderBy(x => x.Id).Take(batchSize).ToList();
            if (batch.Count == 0) break;
            var rows = batch.Select(x => new LogArchive
            {
                Id = x.Id, LogType = x.LogType ?? AuditService.Category(x.Action, x.StatusCode),
                TraceId = x.TraceId, TenantId = x.TenantId, ArchivedAt = now, Payload = JsonSerializer.Serialize(x, JsonSerializerOptions.Web)
            }).ToList();
            Store.Atomic(() =>
            {
                stop.ThrowIfCancellationRequested();
                if (Settings.Version != setting.Version) throw Fault.Conflict();
                Store.Db.Insertable(rows).ExecuteCommand();
                var ids = rows.Select(x => x.Id).ToArray();
                if (Store.Db.Deleteable<AuditLog>().Where(x => ids.Contains(x.Id)).ExecuteCommand() != ids.Length)
                    throw Fault.Conflict();
                return true;
            });
            runtimeCount += rows.Count(x => x.LogType == "RUNTIME");
            auditCount += rows.Count(x => x.LogType != "RUNTIME");
        }
        int calls = 0, tasks = 0;
        if (setting.OpenApiEnabled != false)
        {
            var cutoff = now.AddDays(-(setting.OpenApiRetentionDays ?? setting.AuditRetentionDays));
            foreach (var tenant in new[] { db.Workspace(Store.Owner) })
            {
                var local = db.For(tenant);
                if (tenant.Status != 1 && !local.Db.DbMaintenance.IsAnyTable("sys_open_api_call_log", false)) continue;
                while (true)
                {
                    stop.ThrowIfCancellationRequested();
                    var batch = local.Rows<OpenApiCallLog>().Where(x => x.CalledAt < cutoff).Take(batchSize).ToList();
                    if (batch.Count == 0) break;
                    // 独立库无法参与主库本地事务。先按全局 ID 幂等写入，再删源；中断后重跑可续接。
                    var ids = batch.Select(x => x.Id).ToArray();
                    var done = Store.Rows<LogArchive>().Where(x => ids.Contains(x.Id) && x.LogType == "OPEN_API" && x.TenantId == tenant.Id)
                        .Select(x => x.Id).ToList();
                    var additions = batch.Where(x => !done.Contains(x.Id)).Select(x => new LogArchive
                    {
                        Id = x.Id, TraceId = x.TraceId, TenantId = tenant.Id, LogType = "OPEN_API",
                        ArchivedAt = now, Payload = JsonSerializer.Serialize(x, JsonSerializerOptions.Web)
                    }).ToList();
                    if (Settings.Version != setting.Version) throw Fault.Conflict();
                    if (additions.Count > 0) Store.Db.Insertable(additions).ExecuteCommand();
                    calls += local.Db.Deleteable<OpenApiCallLog>().Where(x => x.TenantId == tenant.Id && ids.Contains(x.Id)).ExecuteCommand();
                }
            }
        }
        if (setting.TaskEnabled != false)
        {
            var cutoff = now.AddDays(-(setting.TaskRetentionDays ?? setting.RuntimeRetentionDays));
            while (true)
            {
                stop.ThrowIfCancellationRequested();
                var batch = Store.Rows<ScheduledTaskLog>().Where(x => x.FinishedAt < cutoff).Take(batchSize).ToList();
                if (batch.Count == 0) break;
                var ids = batch.Select(x => x.Id).ToArray();
                tasks += Store.Atomic(() =>
                {
                    if (Settings.Version != setting.Version) throw Fault.Conflict();
                    Store.Db.Insertable(batch.Select(x => new LogArchive { Id = x.Id, TraceId = x.TraceId, TenantId = Store.Owner, LogType = "TASK",
                        ArchivedAt = now, Payload = JsonSerializer.Serialize(x, JsonSerializerOptions.Web) }).ToList()).ExecuteCommand();
                    var removed = Store.Db.Deleteable<ScheduledTaskLog>().Where(x => ids.Contains(x.Id)).ExecuteCommand();
                    return removed == ids.Length ? removed : throw Fault.Conflict();
                });
            }
        }
        setting.LastArchivedAt = clock.GetUtcNow().UtcDateTime;
        if (Store.Owner == Store.System)
            Store.Db.Updateable(setting).UpdateColumns(x => x.LastArchivedAt)
                .Where(x => x.Id == setting.Id && x.TenantId == Store.System).ExecuteCommand();
        return new(auditCount, runtimeCount, setting.LastArchivedAt.Value, calls, tasks);
    }
}
