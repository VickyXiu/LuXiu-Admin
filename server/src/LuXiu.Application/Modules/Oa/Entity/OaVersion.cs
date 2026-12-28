using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>发布时冻结的流程、表单和打印版本。</summary>
[SugarTable("oa_process_version")]
[SugarIndex("uq_oa_version_1", nameof(TenantId), OrderByType.Asc, nameof(DefinitionId), OrderByType.Asc, nameof(VersionNo), OrderByType.Asc, true)]
public sealed class OaVersion : EntityBaseTenant
{
    /// <summary>流程标识。</summary>
    [SugarColumn(ColumnName = "definition_id")]
    public long DefinitionId { get; set; }
    /// <summary>发布版本号。</summary>
    [SugarColumn(ColumnName = "version_no")]
    public int VersionNo { get; set; }
    /// <summary>发布时的流程编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>发布时的流程名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>审批分类值。</summary>
    [SugarColumn(ColumnName = "category", Length = 64)]
    public string Category { get; set; } = "";
    /// <summary>绑定表单。</summary>
    [SugarColumn(ColumnName = "form_id", IsNullable = true)]
    public long? FormId { get; set; }
    /// <summary>表单发布序号。</summary>
    [SugarColumn(ColumnName = "form_version", IsNullable = true)]
    public int? FormVersion { get; set; }
    /// <summary>关联的打印模板快照。</summary>
    [SugarColumn(ColumnName = "print_template_version_id", IsNullable = true)]
    public long? PrintTemplateVersionId { get; set; }
    /// <summary>发布时的表单结构。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "form_json", ColumnDataType = "longtext")]
    public string FormJson { get; set; } = "";
    /// <summary>发布时的流程树。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "nodes_json", ColumnDataType = "longtext")]
    public string NodesJson { get; set; } = "";
    /// <summary>FORM_SCHEMA 或 CUSTOM_ROUTE。</summary>
    [SugarColumn(ColumnName = "binding_mode", Length = 20, IsNullable = true)]
    public string? BindingMode { get; set; }
    /// <summary>外部业务类型。</summary>
    [SugarColumn(ColumnName = "business_type", Length = 64, IsNullable = true)]
    public string? BusinessType { get; set; }
    /// <summary>站内详情路由，可包含 {businessKey} 占位符。</summary>
    [SugarColumn(ColumnName = "detail_route", Length = 256, IsNullable = true)]
    public string? DetailRoute { get; set; }
    /// <summary>受保护的回调配置，只在管理详情中返回不含密钥的投影。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "webhook_cipher", ColumnDataType = "text", IsNullable = true)]
    public string? WebhookCipher { get; set; }
    /// <summary>子流程节点与发布时锁定的版本标识。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "children_json", ColumnDataType = "text", IsNullable = true)]
    public string? ChildrenJson { get; set; }
}
