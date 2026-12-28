namespace LuXiu.Core;

/// <summary>账号附属组织，主组织由账号表维护。</summary>
[SugarTable("sys_user_org")]
[SugarIndex("uq_user_org", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(OrgId), OrderByType.Asc, true)]
public sealed class UserOrganization : EntityBaseTenant
{
    /// <summary>账号标识。</summary>
    [SugarColumn(ColumnName = "user_id")] public long UserId { get; set; }
    /// <summary>附属组织。</summary>
    [SugarColumn(ColumnName = "org_id")] public long OrgId { get; set; }
}
