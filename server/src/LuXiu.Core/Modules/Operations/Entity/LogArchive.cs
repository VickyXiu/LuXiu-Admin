namespace LuXiu.Core;

/// <summary>在线日志的只读归档，保留原始日志标识。</summary>
[SugarTable("sys_log_archive")]
public sealed class LogArchive : EntityBaseTenantId
{
    /// <summary>日志类别。</summary>
    [SugarColumn(ColumnName = "log_type", Length = 16)]
    public string LogType { get; set; } = "";
    /// <summary>归档时间。</summary>
    [SugarColumn(ColumnName = "archived_at")]
    public DateTime ArchivedAt { get; set; }
    /// <summary>原始结构化日志。</summary>
    [SugarColumn(ColumnName = "payload", ColumnDataType = "longtext")]
    public string Payload { get; set; } = "";
    /// <summary>链路标识</summary>
    [SugarColumn(ColumnName = "trace_id", IsNullable = true, Length = 128)]
    public string? TraceId { get; set; }
}
