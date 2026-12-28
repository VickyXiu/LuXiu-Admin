namespace LuXiu.Application;

/// <summary>打印模板布局和当前发布信息。</summary>
[SugarTable("sys_print_template")]
[SugarIndex("uq_sys_print_template", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class PrintTemplate : EntityBaseTenant
{
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>分类。</summary>
    [SugarColumn(ColumnName = "category", Length = 64)]
    public string Category { get; set; } = "";
    /// <summary>纸张规格。</summary>
    [SugarColumn(ColumnName = "paper_size", Length = 32)]
    public string PaperSize { get; set; } = "";
    /// <summary>纸张方向。</summary>
    [SugarColumn(ColumnName = "orientation", Length = 32)]
    public string Orientation { get; set; } = "";
    /// <summary>打印布局的JSON字符串。</summary>
    [SugarColumn(ColumnName = "layout_json", ColumnDataType = "longtext")]
    public string LayoutJson { get; set; } = "";
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>已发布版本号。</summary>
    [SugarColumn(ColumnName = "published_version")]
    public int PublishedVersion { get; set; }
    /// <summary>退役时间。</summary>
    [SugarColumn(ColumnName = "retired_at", IsNullable = true)]
    public DateTime? RetiredAt { get; set; }
    /// <summary>草稿、已发布或已退役。</summary>
    [SugarColumn(IsIgnore = true)]
    public string Lifecycle => RetiredAt.HasValue ? "RETIRED" : PublishedVersion > 0 ? "PUBLISHED" : "DRAFT";
    /// <summary>业务绑定元数据。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "binding_json", ColumnDataType = "text", IsNullable = true)]
    public string? BindingJson { get; set; }
    /// <summary>业务对象或已保存报表绑定。</summary>
    [SugarColumn(IsIgnore = true)]
    public PrintBinding? Binding => BindingJson == null ? null : JsonSerializer.Deserialize<PrintBinding>(BindingJson);
}
