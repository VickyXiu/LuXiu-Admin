namespace LuXiu.Core;

/// <summary>内置任务的调度配置及最近运行结果。</summary>
[SugarTable("sys_scheduled_task")]
[SugarIndex("uq_sys_scheduled_task", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class ScheduledTask : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => ScheduledTaskSeed.Business(Code);

    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>任务调度表达式。</summary>
    [SugarColumn(ColumnName = "cron_expression", Length = 120)]
    public string CronExpression { get; set; } = "";
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; } = 1;
    [SugarColumn(IsIgnore = true)] internal bool InheritedStart { get; set; }
    /// <summary>最近运行时间。</summary>
    [SugarColumn(ColumnName = "last_run_at", IsNullable = true)]
    public DateTime? LastRunAt { get; set; }
    /// <summary>最近执行状态。</summary>
    [SugarColumn(ColumnName = "last_status", Length = 32)]
    public string LastStatus { get; set; } = "";
    /// <summary>上次执行耗时，单位为毫秒。</summary>
    [SugarColumn(ColumnName = "last_duration_ms")]
    public int LastDurationMs { get; set; }
    /// <summary>最近执行结果说明。</summary>
    [SugarColumn(ColumnName = "last_message", Length = 500)]
    public string LastMessage { get; set; } = "";
    /// <summary>下次调度时间</summary>
    [SugarColumn(ColumnName = "next_run_at", IsNullable = true)]
    public DateTime? NextRunAt { get; set; }
    /// <summary>错过执行策略</summary>
    [SugarColumn(ColumnName = "misfire_policy", IsNullable = true, Length = 255)]
    public string? MisfirePolicy { get; set; }
    /// <summary>调度备注</summary>
    [SugarColumn(ColumnName = "remark", IsNullable = true, Length = 500)]
    public string? Remark { get; set; }
    /// <summary>调度方式。</summary>
    [SugarColumn(IsIgnore = true)] public string ScheduleMode => IntervalMs == null ? "CRON" : "INTERVAL";
    /// <summary>固定间隔毫秒数，Cron 任务留空。</summary>
    [SugarColumn(IsIgnore = true)] public int? IntervalMs => CronExpression.EndsWith("ms", StringComparison.Ordinal)
        && int.TryParse(CronExpression[..^2], out var ms) ? ms : null;
    /// <summary>是否允许发起人工执行。</summary>
    [SugarColumn(IsIgnore = true)] public bool CanTrigger => Status != 3 && ScheduledTaskSeed.Known(Code);
    /// <summary>本机执行或集群单次执行。</summary>
    [SugarColumn(IsIgnore = true)] public bool InstanceLocal => ScheduledTaskSeed.Local(Code);
}
