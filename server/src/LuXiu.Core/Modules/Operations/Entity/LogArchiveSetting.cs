namespace LuXiu.Core;

/// <summary>日志归档保留策略。</summary>
[SugarTable("sys_log_archive_setting")]
[SugarIndex("uq_logarchivesetting_tenant", nameof(TenantId), OrderByType.Asc, true)]
public sealed class LogArchiveSetting : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => nameof(LogArchiveSetting);

    /// <summary>审计日志保留天数。</summary>
    [SugarColumn(ColumnName = "audit_retention_days")]
    public int AuditRetentionDays { get; set; }
    /// <summary>运行日志保留天数。</summary>
    [SugarColumn(ColumnName = "runtime_retention_days")]
    public int RuntimeRetentionDays { get; set; }
    /// <summary>是否自动归档。</summary>
    [SugarColumn(ColumnName = "auto_archive_enabled")]
    public bool AutoArchiveEnabled { get; set; }
    /// <summary>上次归档时间。</summary>
    [SugarColumn(ColumnName = "last_archived_at", IsNullable = true)]
    public DateTime? LastArchivedAt { get; set; }
    /// <summary>开放调用保留天数</summary>
    [SugarColumn(ColumnName = "open_api_retention_days", IsNullable = true)]
    public int? OpenApiRetentionDays { get; set; }
    /// <summary>任务历史保留天数</summary>
    [SugarColumn(ColumnName = "task_retention_days", IsNullable = true)]
    public int? TaskRetentionDays { get; set; }
    /// <summary>是否归档该来源</summary>
    [SugarColumn(ColumnName = "audit_enabled", IsNullable = true)]
    public bool? AuditEnabled { get; set; }
    /// <summary>是否归档该来源</summary>
    [SugarColumn(ColumnName = "runtime_enabled", IsNullable = true)]
    public bool? RuntimeEnabled { get; set; }
    /// <summary>是否归档该来源</summary>
    [SugarColumn(ColumnName = "open_api_enabled", IsNullable = true)]
    public bool? OpenApiEnabled { get; set; }
    /// <summary>是否归档该来源</summary>
    [SugarColumn(ColumnName = "task_enabled", IsNullable = true)]
    public bool? TaskEnabled { get; set; }
    /// <summary>每天归档时刻</summary>
    [SugarColumn(ColumnName = "run_at", IsNullable = true, Length = 8)]
    public string? RunAt { get; set; }
}
