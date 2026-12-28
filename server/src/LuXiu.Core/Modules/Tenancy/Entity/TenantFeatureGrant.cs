namespace LuXiu.Core;

/// <summary>企业功能授权快照。</summary>
[SugarTable("sys_tenant_feature_grant")]
[SugarIndex("ux_feature_grant_tenant", nameof(TenantId), OrderByType.Asc, true)]
public sealed class TenantFeatureGrant : EntityBase
{
    /// <summary>企业标识。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
    /// <summary>来源套餐。</summary>
    [SugarColumn(ColumnName = "package_id", IsNullable = true)]
    public long? PackageId { get; set; }
    /// <summary>有效功能集合。</summary>
    [SugarColumn(ColumnName = "granted_menu_ids", ColumnDataType = "longtext", IsJson = true)]
    public long[] GrantedMenuIds { get; set; } = [];
    /// <summary>授权备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
}
