using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>租户认证源。</summary>
[SugarTable("sys_auth_provider")]
[SugarIndex("uq_auth_provider", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class AuthProvider : EntityBaseTenant
{
    /// <summary>认证协议。</summary>
    [SugarColumn(ColumnName = "provider_type", Length = 24)] public string ProviderType { get; set; } = "";
    /// <summary>编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)] public string Code { get; set; } = "";
    /// <summary>显示名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)] public string Name { get; set; } = "";
    /// <summary>图标。</summary>
    [SugarColumn(ColumnName = "icon", Length = 64)] public string Icon { get; set; } = "";
    /// <summary>是否开放登录。</summary>
    [SugarColumn(ColumnName = "enabled")] public bool Enabled { get; set; }
    /// <summary>显示顺序。</summary>
    [SugarColumn(ColumnName = "sort_no")] public int SortNo { get; set; }
    /// <summary>非敏感连接参数。</summary>
    [SugarColumn(ColumnName = "config_json", Length = 4000)] public string ConfigJson { get; set; } = "";
    /// <summary>密钥密文。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "secret_cipher", Length = 1024)] public string SecretCipher { get; set; } = "";
    /// <summary>说明。</summary>
    [SugarColumn(ColumnName = "remark", Length = 255)] public string Remark { get; set; } = "";
    /// <summary>是否已存入密钥。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasSecret => SecretCipher.Length != 0;
    /// <summary>仅返回掩码。</summary>
    [SugarColumn(IsIgnore = true)] public string Secret => HasSecret ? "******" : "";
}
