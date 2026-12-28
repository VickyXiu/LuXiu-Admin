namespace LuXiu.Application;

/// <summary>发布时保存的打印模板快照。</summary>
[SugarTable("sys_print_template_version")]
[SugarIndex("uq_sys_print_template_version", nameof(TenantId), OrderByType.Asc, nameof(TemplateId), OrderByType.Asc, nameof(VersionNo), OrderByType.Asc, true)]
public sealed class PrintTemplateVersion : EntityBaseTenant
{
    /// <summary>打印模板标识。</summary>
    [SugarColumn(ColumnName = "template_id")]
    public long TemplateId { get; set; }
    /// <summary>发布版本号。</summary>
    [SugarColumn(ColumnName = "version_no")]
    public int VersionNo { get; set; }
    /// <summary>打印布局的JSON字符串。</summary>
    [SugarColumn(ColumnName = "layout_json", ColumnDataType = "longtext")]
    public string LayoutJson { get; set; } = "";
    /// <summary>发布时间。</summary>
    [SugarColumn(ColumnName = "published_at")]
    public DateTime PublishedAt { get; set; }
    /// <summary>发布人姓名。</summary>
    [SugarColumn(ColumnName = "published_by_name", Length = 64)]
    public string PublishedByName { get; set; } = "";
    /// <summary>业务绑定元数据。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "binding_json", ColumnDataType = "text", IsNullable = true)]
    public string? BindingJson { get; set; }
    /// <summary>业务对象或已保存报表绑定。</summary>
    [SugarColumn(IsIgnore = true)]
    public PrintBinding? Binding => BindingJson == null ? null : JsonSerializer.Deserialize<PrintBinding>(BindingJson);
    /// <summary>发布时的纸张、方向及模板标识。</summary>
    [SugarColumn(ColumnName = "page_json", ColumnDataType = "text", IsNullable = true)]
    public string? PageJson { get; set; }
}
