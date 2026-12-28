namespace LuXiu.Core;

/// <summary>角色自定义数据范围内的组织。</summary>
[SugarTable("sys_role_org")]
[SugarIndex("uq_sys_role_org", nameof(TenantId), OrderByType.Asc, nameof(RoleId), OrderByType.Asc, nameof(OrgId), OrderByType.Asc, true)]
public sealed class RoleOrg : EntityBaseTenant
{
    /// <summary>角色标识。</summary>
    [SugarColumn(ColumnName = "role_id")]
    public long RoleId { get; set; }
    /// <summary>组织标识。</summary>
    [SugarColumn(ColumnName = "org_id")]
    public long OrgId { get; set; }
}
