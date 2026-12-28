namespace LuXiu.Core;

/// <summary>应用写操作的幂等结果与重试状态。</summary>
[SugarTable("sys_open_api_request")]
[SugarIndex("uq_open_request", nameof(TenantId), OrderByType.Asc, nameof(AppId), OrderByType.Asc, nameof(Fingerprint), OrderByType.Asc, true)]
public sealed class OpenRequest : EntityBaseTenant
{
    /// <summary>应用标识。</summary>
    [SugarColumn(ColumnName = "app_id")]
    public long AppId { get; set; }
    /// <summary>幂等键摘要。</summary>
    [SugarColumn(ColumnName = "fingerprint", Length = 64)]
    public string Fingerprint { get; set; } = "";
    /// <summary>请求摘要。</summary>
    [SugarColumn(ColumnName = "digest", Length = 64)]
    public string Digest { get; set; } = "";
    /// <summary>处理状态。</summary>
    [SugarColumn(ColumnName = "state", Length = 20)]
    public string State { get; set; } = "";
    /// <summary>原响应状态。</summary>
    [SugarColumn(ColumnName = "status_code")]
    public int StatusCode { get; set; }
    /// <summary>执行次数。</summary>
    [SugarColumn(ColumnName = "attempts")]
    public int Attempts { get; set; }
    /// <summary>复用截止时间。</summary>
    [SugarColumn(ColumnName = "expires_at")]
    public DateTime ExpiresAt { get; set; }
    /// <summary>加密结果。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "result", ColumnDataType = "longtext")]
    public string Result { get; set; } = "";
}
