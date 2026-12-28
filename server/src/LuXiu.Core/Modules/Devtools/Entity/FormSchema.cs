namespace LuXiu.Core;

/// <summary>租户表单结构及发布版本。</summary>
[SugarTable("sys_form_schema")]
[SugarIndex("uq_sys_form_schema", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class FormSchema : EntityBaseTenant
{
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>表单结构的JSON字符串。</summary>
    [SugarColumn(ColumnName = "schema_json", ColumnDataType = "longtext")]
    public string SchemaJson { get; set; } = "";
    /// <summary>发布时的表单结构，编辑草稿不会改写已发布内容。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "published_schema_json", ColumnDataType = "longtext", IsNullable = true)]
    public string? PublishedSchemaJson { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>已发布版本号。</summary>
    [SugarColumn(ColumnName = "published_version")]
    public int PublishedVersion { get; set; }
}
