namespace LuXiu.Application;

/// <summary>报表数据集对租户的授权。</summary>
[SugarTable("sys_report_dataset_grant")]
[SugarIndex("uq_sys_report_dataset_grant", nameof(TenantId), OrderByType.Asc, nameof(DatasetId), OrderByType.Asc, true)]
public sealed class ReportDatasetGrant : EntityBaseTenant
{
    /// <summary>数据集标识。</summary>
    [SugarColumn(ColumnName = "dataset_id")]
    public long DatasetId { get; set; }
    /// <summary>是否启用。</summary>
    [SugarColumn(ColumnName = "enabled")]
    public bool Enabled { get; set; }
}
