namespace LuXiu.Core;

/// <summary>租户角色和数据范围。</summary>
[SugarTable("sys_role")]
[SugarIndex("uq_sys_role_tenant_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Role : EntityBaseTenant
{
    /// <summary>授权菜单标识列表。</summary>
    [SugarColumn(IsIgnore = true)] public long[] MenuIds { get; set; } = [];
    /// <summary>自定义数据范围的组织标识列表。</summary>
    [SugarColumn(IsIgnore = true)] public long[] CustomOrgIds { get; set; } = [];
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>角色数据范围。</summary>
    [SugarColumn(ColumnName = "data_scope")]
    public int DataScope { get; set; }
    /// <summary>排序号。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>逐权限范围。</summary>
    [SugarColumn(IsIgnore = true)]
    public PermissionScope[] PermissionScopes { get; set; } = [];
}
