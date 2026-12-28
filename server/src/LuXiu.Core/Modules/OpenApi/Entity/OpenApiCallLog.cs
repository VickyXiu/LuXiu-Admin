namespace LuXiu.Core;

/// <summary>开放应用接口调用记录。</summary>
[SugarTable("sys_open_api_call_log")]
[SugarIndex("ix_sys_open_api_call_log_trace", nameof(TraceId), OrderByType.Asc, false)]
public sealed class OpenApiCallLog : EntityBaseTenant
{
    /// <summary>开放应用标识。</summary>
    [SugarColumn(ColumnName = "app_id")]
    public long AppId { get; set; }
    /// <summary>应用访问标识。</summary>
    [SugarColumn(ColumnName = "app_key", Length = 64)]
    public string AppKey { get; set; } = "";
    /// <summary>服务端点。</summary>
    [SugarColumn(ColumnName = "endpoint", Length = 255)]
    public string Endpoint { get; set; } = "";
    /// <summary>请求方法。</summary>
    [SugarColumn(ColumnName = "http_method", Length = 12)]
    public string HttpMethod { get; set; } = "";
    /// <summary>HTTP响应状态码。</summary>
    [SugarColumn(ColumnName = "status_code")]
    public int StatusCode { get; set; }
    /// <summary>耗时，单位为毫秒。</summary>
    [SugarColumn(ColumnName = "duration_ms")]
    public int DurationMs { get; set; }
    /// <summary>请求来源地址。</summary>
    [SugarColumn(ColumnName = "ip", Length = 64)]
    public string Ip { get; set; } = "";
    /// <summary>用于日志联查的请求追踪标识。</summary>
    [SugarColumn(ColumnName = "trace_id", Length = 64)]
    public string TraceId { get; set; } = "";
    /// <summary>接口调用时间。</summary>
    [SugarColumn(ColumnName = "called_at")]
    public DateTime CalledAt { get; set; }
    /// <summary>签名密钥标识</summary>
    [SugarColumn(ColumnName = "key_id", IsNullable = true)]
    public long? KeyId { get; set; }
    /// <summary>端点范围</summary>
    [SugarColumn(ColumnName = "scope", IsNullable = true, Length = 100)]
    public string? Scope { get; set; }
    /// <summary>安全错误码</summary>
    [SugarColumn(ColumnName = "error_code", IsNullable = true, Length = 100)]
    public string? ErrorCode { get; set; }
    /// <summary>不含请求内容的请求摘要</summary>
    [SugarColumn(ColumnName = "request_summary", IsNullable = true, Length = 256)]
    public string? RequestSummary { get; set; }
    /// <summary>安全响应摘要</summary>
    [SugarColumn(ColumnName = "response_summary", IsNullable = true, Length = 256)]
    public string? ResponseSummary { get; set; }
    /// <summary>原请求关联标识</summary>
    [SugarColumn(ColumnName = "request_id", IsNullable = true)]
    public long? RequestId { get; set; }
    /// <summary>执行序次</summary>
    [SugarColumn(ColumnName = "attempt", IsNullable = true)]
    public int? Attempt { get; set; }
    /// <summary>是否复用已有结果</summary>
    [SugarColumn(ColumnName = "reused", IsNullable = true)]
    public bool? Reused { get; set; }
    /// <summary>批次项数</summary>
    [SugarColumn(ColumnName = "batch_count", IsNullable = true)]
    public int? BatchCount { get; set; }
    /// <summary>认证耗时毫秒</summary>
    [SugarColumn(ColumnName = "verify_ms", IsNullable = true)]
    public int? VerifyMs { get; set; }
    /// <summary>调用记录来源。</summary>
    [SugarColumn(IsIgnore = true)]
    public string Source { get; set; } = "LIVE";
}
