namespace LuXiu.Core;

/// <summary>企业巡检进度。首次执行才产生，不构成对计划、开关或归档策略的覆盖。</summary>
[SugarTable("sys_task_progress")]
[SugarIndex("uq_task_progress", nameof(TenantId), OrderByType.Asc, nameof(TaskId), OrderByType.Asc, true)]
internal sealed class TaskProgress : EntityBaseTenant
{
    [SugarColumn(ColumnName = "task_id")]
    public long TaskId { get; set; }
    [SugarColumn(ColumnName = "definition_id")]
    public long DefinitionId { get; set; }
    [SugarColumn(ColumnName = "definition_version")]
    public int DefinitionVersion { get; set; }
    [SugarColumn(ColumnName = "last_run_at", IsNullable = true)]
    public DateTime? LastRunAt { get; set; }
    [SugarColumn(ColumnName = "last_status", Length = 32)]
    public string LastStatus { get; set; } = "";
    [SugarColumn(ColumnName = "last_duration_ms")]
    public int LastDurationMs { get; set; }
    [SugarColumn(ColumnName = "last_message", Length = 500)]
    public string LastMessage { get; set; } = "";
    [SugarColumn(ColumnName = "next_run_at", IsNullable = true)]
    public DateTime? NextRunAt { get; set; }
    [SugarColumn(ColumnName = "last_archived_at", IsNullable = true)]
    public DateTime? LastArchivedAt { get; set; }

    internal static List<ScheduledTask> Read(Store store)
    {
        var tasks = store.Effective<ScheduledTask>();
        if (store.Owner == Store.System) return tasks;
        tasks.RemoveAll(t => !ScheduledTaskSeed.Business(t.Code));
        var progress = store.Rows<TaskProgress>().ToList().ToDictionary(r => r.TaskId);
        foreach (var task in tasks)
        {
            var row = progress.GetValueOrDefault(task.Id);
            task.LastRunAt = row?.LastRunAt;
            task.LastStatus = row?.LastStatus ?? "";
            task.LastDurationMs = row?.LastDurationMs ?? 0;
            task.LastMessage = row?.LastMessage ?? "";
            if (row != null && row.DefinitionId == (task.OverrideId ?? task.Id) && row.DefinitionVersion == task.Version)
                task.NextRunAt = row.NextRunAt;
            else task.InheritedStart = !task.IsOverridden;
        }
        return tasks;
    }

    internal static void Record(Store store, ScheduledTask task)
    {
        if (store.Owner == Store.System)
        {
            // 执行摘要不改变配置版本，不会使所有租户的计划和配置缓存失效。
            store.Db.Updateable(task)
                .UpdateColumns(t => new { t.LastRunAt, t.LastStatus, t.LastDurationMs, t.LastMessage, t.NextRunAt })
                .Where(t => t.Id == task.Id && t.TenantId == Store.System && t.Version == task.Version).ExecuteCommand();
            return;
        }
        var row = store.Rows<TaskProgress>().First(p => p.TaskId == task.Id) ?? new TaskProgress { TaskId = task.Id };
        row.DefinitionId = task.OverrideId ?? task.Id;
        row.DefinitionVersion = task.Version;
        row.LastRunAt = task.LastRunAt;
        row.LastStatus = task.LastStatus;
        row.LastMessage = task.LastMessage;
        row.LastDurationMs = task.LastDurationMs;
        row.NextRunAt = task.NextRunAt;
        if (task.Code == ScheduledTaskSeed.Archive && task.LastStatus == "SUCCESS")
            row.LastArchivedAt = task.LastRunAt;
        if (row.Id == 0) store.Add(row);
        else store.Save(row, row.Version);
    }
}
