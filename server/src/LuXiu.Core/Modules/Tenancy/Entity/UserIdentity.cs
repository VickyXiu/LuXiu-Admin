namespace LuXiu.Core;

/// <summary>外部身份绑定。</summary>
[SugarTable("sys_user_identity")]
[SugarIndex("uq_identity_external", nameof(TenantId), OrderByType.Asc, nameof(ProviderId), OrderByType.Asc, nameof(ExternalId), OrderByType.Asc, true)]
[SugarIndex("uq_identity_user", nameof(TenantId), OrderByType.Asc, nameof(ProviderId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class UserIdentity : EntityBaseTenant
{
    /// <summary>账号标识。</summary>
    [SugarColumn(ColumnName = "user_id")] public long UserId { get; set; }
    /// <summary>认证源标识。</summary>
    [SugarColumn(ColumnName = "provider_id")] public long ProviderId { get; set; }
    /// <summary>认证协议。</summary>
    [SugarColumn(ColumnName = "provider_type", Length = 24)] public string ProviderType { get; set; } = "";
    /// <summary>外部稳定标识。</summary>
    [SugarColumn(ColumnName = "external_id", Length = 128)] public string ExternalId { get; set; } = "";
    /// <summary>外部账号。</summary>
    [SugarColumn(ColumnName = "external_account", Length = 128)] public string ExternalAccount { get; set; } = "";
    /// <summary>外部姓名。</summary>
    [SugarColumn(ColumnName = "external_name", Length = 128)] public string ExternalName { get; set; } = "";
    /// <summary>绑定时间。</summary>
    [SugarColumn(ColumnName = "bound_at")] public DateTime BoundAt { get; set; }

    // 身份标识仅用于关联账号，不能作为姓名展示或持久化。
    internal static string? NameForDisplay(string externalId, string? value)
    {
        var name = value?.Trim();
        return string.IsNullOrEmpty(name) || name == externalId.Trim() ? null : name;
    }
}
