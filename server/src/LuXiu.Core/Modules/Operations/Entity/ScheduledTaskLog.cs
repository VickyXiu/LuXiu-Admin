namespace LuXiu.Core;

/// <summary>每次手工或自动调度的执行结果。</summary>
[SugarTable("sys_scheduled_task_log")]
[SugarIndex("ix_task_log_started", nameof(TaskId), OrderByType.Asc, nameof(StartedAt), OrderByType.Desc, false)]
public sealed class ScheduledTaskLog : EntityBaseTenantId
{
    /// <summary>执行记录所属租户的当前名称，租户不可用时为空。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? TenantName { get; internal set; }
    /// <summary>任务标识。</summary>
    [SugarColumn(ColumnName = "task_id")]
    public long TaskId { get; set; }
    /// <summary>任务编码。</summary>
    [SugarColumn(ColumnName = "task_code", Length = 64)]
    public string TaskCode { get; set; } = "";
    /// <summary>触发方式，SCHEDULED或MANUAL。</summary>
    [SugarColumn(ColumnName = "trigger_type", Length = 16)]
    public string TriggerType { get; set; } = "";
    /// <summary>执行节点标识。</summary>
    [SugarColumn(ColumnName = "node_id", Length = 128)]
    public string NodeId { get; set; } = "";
    /// <summary>执行结果，SUCCESS、FAILED或SKIPPED_LOCKED。</summary>
    [SugarColumn(ColumnName = "status", Length = 24)]
    public string Status { get; set; } = "";
    /// <summary>开始时间。</summary>
    [SugarColumn(ColumnName = "started_at")]
    public DateTime StartedAt { get; set; }
    /// <summary>结束时间。</summary>
    [SugarColumn(ColumnName = "finished_at")]
    public DateTime FinishedAt { get; set; }
    /// <summary>执行耗时毫秒数。</summary>
    [SugarColumn(ColumnName = "duration_ms")]
    public int DurationMs { get; set; }
    /// <summary>执行摘要或错误码。</summary>
    [SugarColumn(ColumnName = "message", Length = 500)]
    public string Message { get; set; } = "";
    /// <summary>触发请求或调度追踪标识。</summary>
    [SugarColumn(ColumnName = "trace_id", Length = 128)]
    public string TraceId { get; set; } = "";
    /// <summary>被重试的执行记录</summary>
    [SugarColumn(ColumnName = "retry_of_id", IsNullable = true)]
    public long? RetryOfId { get; set; }
    /// <summary>已受理的重试记录</summary>
    [SugarColumn(ColumnName = "retried_by_id", IsNullable = true)]
    public long? RetriedById { get; set; }
    /// <summary>执行记录的存放位置。</summary>
    [SugarColumn(IsIgnore = true)] public string Source { get; set; } = "LIVE";
}
