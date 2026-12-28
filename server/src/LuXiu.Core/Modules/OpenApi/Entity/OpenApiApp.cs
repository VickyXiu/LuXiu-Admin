using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>租户开放应用与接口授权范围。</summary>
[SugarTable("sys_open_api_app")]
[SugarIndex("uq_sys_open_api_app", nameof(TenantId), OrderByType.Asc, nameof(AppKey), OrderByType.Asc, true)]
public sealed class OpenApiApp : EntityBaseTenant
{
    /// <summary>应用访问标识。</summary>
    [SugarColumn(ColumnName = "app_key", Length = 64)]
    public string AppKey { get; set; } = "";
    /// <summary>应用密钥哈希。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "app_secret_hash", Length = 128)]
    public string AppSecretHash { get; set; } = "";
    /// <summary>由数据保护服务加密的签名密钥，旧应用轮换后填充。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "app_secret_encrypted", Length = 512, IsNullable = true)]
    public string? EncryptedSecret { get; set; }
    /// <summary>旧应用仅保留了不可逆哈希，需轮换密钥。</summary>
    [SugarColumn(IsIgnore = true)] public bool RequiresRotation => string.IsNullOrEmpty(EncryptedSecret);
    /// <summary>应用密钥的固定掩码。</summary>
    [SugarColumn(IsIgnore = true)] public string? AppSecretMasked => HasSecret ? "******" : null;
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>序列化后的授权范围。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "allowed_scopes", ColumnDataType = "longtext")]
    public string AllowedScopesJson { get; set; } = "[]";
    /// <summary>每分钟请求次数上限。</summary>
    [SugarColumn(ColumnName = "rate_limit_per_min")]
    public int RateLimitPerMin { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>到期时间。</summary>
    [SugarColumn(ColumnName = "expire_time", IsNullable = true)]
    public DateTime? ExpireTime { get; set; }

    /// <summary>应用获准访问的接口范围。</summary>
    [SugarColumn(IsIgnore = true)] public string[] AllowedScopes => JsonSerializer.Deserialize<string[]>(AllowedScopesJson) ?? [];
    /// <summary>是否已配置密钥。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasSecret => !RequiresRotation || AppSecretHash.Length > 0;
    /// <summary>仅在新建或轮换时返回的应用密钥。</summary>
    [SugarColumn(IsIgnore = true), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AppSecret { get; set; }
    /// <summary>默认密钥标识</summary>
    [SugarColumn(ColumnName = "default_key_id", IsNullable = true)]
    public long? DefaultKeyId { get; set; }
    /// <summary>逐端点数据授权</summary>
    [JsonIgnore, SugarColumn(ColumnName = "grants_json", IsNullable = true, ColumnDataType = "longtext")]
    public string? GrantsJson { get; set; }
    /// <summary>各端点可访问的组织。</summary>
    [SugarColumn(IsIgnore = true)] public OpenGrant[] Grants => GrantsJson == null ? [] : JsonSerializer.Deserialize<OpenGrant[]>(GrantsJson) ?? [];
}
