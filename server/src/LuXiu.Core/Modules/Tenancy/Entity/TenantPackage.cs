namespace LuXiu.Core;

/// <summary>企业功能套餐。</summary>
[SugarTable("sys_tenant_package")]
[SugarIndex("ux_tenant_package_code", nameof(Code), OrderByType.Asc, true)]
public sealed class TenantPackage : EntityBase
{
    /// <summary>套餐编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>套餐名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>功能菜单集合。</summary>
    [SugarColumn(ColumnName = "menu_ids", ColumnDataType = "longtext", IsJson = true)]
    public long[] MenuIds { get; set; } = [];
    /// <summary>启停状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
}
