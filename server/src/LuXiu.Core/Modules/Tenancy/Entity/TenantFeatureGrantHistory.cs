namespace LuXiu.Core;

/// <summary>企业功能授权变更历史。</summary>
[SugarTable("sys_tenant_feature_grant_history")]
[SugarIndex("ix_grant_tenant_time", nameof(TenantId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc, false)]
public sealed class TenantFeatureGrantHistory : EntityBase
{
    /// <summary>企业标识。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
    /// <summary>来源套餐。</summary>
    [SugarColumn(ColumnName = "package_id", IsNullable = true)]
    public long? PackageId { get; set; }
    /// <summary>原功能集合。</summary>
    [SugarColumn(ColumnName = "before_menu_ids", ColumnDataType = "longtext", IsJson = true)]
    public long[] BeforeMenuIds { get; set; } = [];
    /// <summary>新功能集合。</summary>
    [SugarColumn(ColumnName = "after_menu_ids", ColumnDataType = "longtext", IsJson = true)]
    public long[] AfterMenuIds { get; set; } = [];
    /// <summary>操作者标识。</summary>
    [SugarColumn(ColumnName = "operator_id")]
    public long OperatorId { get; set; }
    /// <summary>操作人。</summary>
    [SugarColumn(ColumnName = "operator_name", Length = 64)]
    public string OperatorName { get; set; } = "";
    /// <summary>变更原因。</summary>
    [SugarColumn(ColumnName = "reason", Length = 500)]
    public string Reason { get; set; } = "";
}
