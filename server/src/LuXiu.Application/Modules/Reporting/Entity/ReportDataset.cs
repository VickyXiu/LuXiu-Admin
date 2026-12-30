namespace LuXiu.Application;

/// <summary>全局报表数据集定义。</summary>
[SugarTable("sys_report_dataset")]
[SugarIndex("uq_sys_report_dataset", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class ReportDataset : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => BuiltIn;

    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>数据源类型。</summary>
    [SugarColumn(ColumnName = "source_type", Length = 32)]
    public string SourceType { get; set; } = "";
    /// <summary>说明。</summary>
    [SugarColumn(ColumnName = "description", Length = 500)]
    public string Description { get; set; } = "";
    /// <summary>列定义的JSON字符串。</summary>
    [SugarColumn(ColumnName = "columns_json", ColumnDataType = "longtext")]
    public string ColumnsJson { get; set; } = "";
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>是否为内置记录。</summary>
    [SugarColumn(ColumnName = "built_in")]
    public bool BuiltIn { get; set; }
    /// <summary>已授权租户标识列表。</summary>
    [SugarColumn(IsIgnore = true)] public long[] GrantedTenantIds { get; set; } = [];
    /// <summary>是否已经显式配置企业授权。</summary>
    [SugarColumn(ColumnName = "grant_configured", DefaultValue = "0")]
    public bool GrantConfigured { get; set; }
}
