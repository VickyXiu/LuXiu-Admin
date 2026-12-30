namespace LuXiu.Core;

/// <summary>应用的独立签名密钥。</summary>
[SugarTable("sys_open_api_key")]
public sealed class ApplicationKey : EntityBaseTenant
{
    /// <summary>仅用于展示的短标识，不参与签名。</summary>
    [SugarColumn(IsIgnore = true)]
    public string KeyLabel => $"Key · {CreatedAt:yyyy-MM-dd HH:mm:ss} · {Id & 0xFFFFFFFF:X8}";

    /// <summary>所属应用。</summary>
    [SugarColumn(ColumnName = "app_id")]
    public long AppId { get; set; }
    /// <summary>独立密文。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "cipher", Length = 512)]
    public string Cipher { get; set; } = "";
    /// <summary>过期时间。</summary>
    [SugarColumn(ColumnName = "expires_at")]
    public DateTime ExpiresAt { get; set; }
    /// <summary>主动吊销时间。</summary>
    [SugarColumn(ColumnName = "revoked_at", IsNullable = true)]
    public DateTime? RevokedAt { get; set; }
    /// <summary>是否为缺省签名密钥。</summary>
    [SugarColumn(ColumnName = "is_primary")]
    public bool IsPrimary { get; set; }
}
