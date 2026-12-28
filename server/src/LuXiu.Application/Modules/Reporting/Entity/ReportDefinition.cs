namespace LuXiu.Application;

/// <summary>租户报表配置。</summary>
[SugarTable("sys_report_definition")]
[SugarIndex("uq_sys_report_definition", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class ReportDefinition : EntityBaseTenant
{
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>数据集标识。</summary>
    [SugarColumn(ColumnName = "dataset_id")]
    public long DatasetId { get; set; }
    /// <summary>报表配置的JSON字符串。</summary>
    [SugarColumn(ColumnName = "config_json", ColumnDataType = "longtext")]
    public string ConfigJson { get; set; } = "";
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
}
