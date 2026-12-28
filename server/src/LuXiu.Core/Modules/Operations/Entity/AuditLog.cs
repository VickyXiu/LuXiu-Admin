namespace LuXiu.Core;

/// <summary>请求与操作者的审计记录。</summary>
[SugarTable("sys_audit_log")]
[SugarIndex("ix_sys_audit_log_trace", nameof(TraceId), OrderByType.Asc, false)]
[SugarIndex("ix_sys_audit_log_tenant_time", nameof(TenantId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Asc, false)]
public sealed class AuditLog : EntityBaseTenantId
{
    /// <summary>日志所属租户的当前名称，租户不可用时为空。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? TenantName { get; internal set; }
    // 导出时展示可见的操作目标，不写入审计快照。
    [SugarColumn(IsIgnore = true)]
    internal string? TargetTenantName { get; set; }
    /// <summary>日志类别。</summary>
    [SugarColumn(ColumnName = "log_type", Length = 16, IsNullable = true)]
    public string? LogType { get; set; }
    /// <summary>耗时，单位为毫秒。</summary>
    [SugarColumn(ColumnName = "duration_ms", IsNullable = true)]
    public int? DurationMs { get; set; }
    /// <summary>操作目标租户标识。</summary>
    [SugarColumn(ColumnName = "target_tenant_id")]
    public long TargetTenantId { get; set; }
    /// <summary>操作者标识。</summary>
    [SugarColumn(ColumnName = "operator_id")]
    public long OperatorId { get; set; }
    /// <summary>操作账号。</summary>
    [SugarColumn(ColumnName = "operator_account", Length = 64)]
    public string OperatorAccount { get; set; } = "";
    /// <summary>操作类型。</summary>
    [SugarColumn(ColumnName = "action", Length = 64)]
    public string Action { get; set; } = "";
    /// <summary>操作对象。</summary>
    [SugarColumn(ColumnName = "resource", Length = 100)]
    public string Resource { get; set; } = "";
    /// <summary>请求路径。</summary>
    [SugarColumn(ColumnName = "request_path", Length = 500)]
    public string RequestPath { get; set; } = "";
    /// <summary>请求方法。</summary>
    [SugarColumn(ColumnName = "http_method", Length = 12)]
    public string HttpMethod { get; set; } = "";
    /// <summary>HTTP响应状态码。</summary>
    [SugarColumn(ColumnName = "status_code")]
    public int StatusCode { get; set; }
    /// <summary>请求来源地址。</summary>
    [SugarColumn(ColumnName = "ip", Length = 64)]
    public string Ip { get; set; } = "";
    /// <summary>浏览器。</summary>
    [SugarColumn(ColumnName = "browser", IsNullable = true, Length = 256)]
    public string? Browser { get; set; }
    /// <summary>操作系统。</summary>
    [SugarColumn(ColumnName = "operating_system", IsNullable = true, Length = 256)]
    public string? OperatingSystem { get; set; }
    /// <summary>离线 IP 归属地。</summary>
    [SugarColumn(ColumnName = "ip_region", IsNullable = true, Length = 256)]
    public string? IpRegion { get; set; }
    /// <summary>是否为内网或回环地址。</summary>
    [SugarColumn(ColumnName = "is_intranet", IsNullable = true)]
    public bool? IsIntranet { get; set; }
    /// <summary>详细说明。</summary>
    [SugarColumn(ColumnName = "detail", Length = 1024)]
    public string Detail { get; set; } = "";
    /// <summary>用于日志联查的请求追踪标识。</summary>
    [SugarColumn(ColumnName = "trace_id", Length = 64)]
    public string TraceId { get; set; } = "";
    /// <summary>创建时间。</summary>
    [SugarColumn(ColumnName = "created_at")]
    public DateTime CreatedAt { get; set; }

    /// <summary>运行日志级别。</summary>
    [SugarColumn(IsIgnore = true)]
    public string Level => StatusCode >= 500 ? "ERROR" : StatusCode >= 400 ? "WARN" : "INFO";
    /// <summary>执行实例</summary>
    [SugarColumn(ColumnName = "instance_id", IsNullable = true, Length = 128)]
    public string? InstanceId { get; set; }
    /// <summary>异常类型，不含堆栈和原文</summary>
    [SugarColumn(ColumnName = "exception_type", IsNullable = true, Length = 128)]
    public string? ExceptionType { get; set; }
    /// <summary>授权审计字段的变更快照</summary>
    [SugarColumn(ColumnName = "changes_json", IsNullable = true, ColumnDataType = "longtext")]
    public string? ChangesJson { get; set; }
    /// <summary>记录位于在线库还是归档区。</summary>
    [SugarColumn(IsIgnore = true)] public string Source { get; set; } = "LIVE";
}
