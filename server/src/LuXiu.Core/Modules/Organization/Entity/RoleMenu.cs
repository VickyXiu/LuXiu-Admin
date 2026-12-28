namespace LuXiu.Core;

/// <summary>角色与授权菜单的关联。</summary>
[SugarTable("sys_role_menu")]
[SugarIndex("uq_sys_role_menu", nameof(TenantId), OrderByType.Asc, nameof(RoleId), OrderByType.Asc, nameof(MenuId), OrderByType.Asc, true)]
public sealed class RoleMenu : EntityBaseTenant
{
    /// <summary>角色标识。</summary>
    [SugarColumn(ColumnName = "role_id")]
    public long RoleId { get; set; }
    /// <summary>基础菜单标识。</summary>
    [SugarColumn(ColumnName = "menu_id")]
    public long MenuId { get; set; }
    /// <summary>权限范围，空值继承角色。</summary>
    [SugarColumn(ColumnName = "data_scope", IsNullable = true)]
    public int? DataScope { get; set; }
    /// <summary>指定的组织集合。</summary>
    [SugarColumn(ColumnName = "org_ids", ColumnDataType = "longtext", IsJson = true, IsNullable = true)]
    public long[]? OrgIds { get; set; }
}
