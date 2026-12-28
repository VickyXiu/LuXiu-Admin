using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>审批流程草稿及当前发布指针。</summary>
[SugarTable("oa_process_def")]
[SugarIndex("uq_oa_def_1", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class OaDefinition : EntityBaseTenant
{
    /// <summary>流程编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>流程名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>租户审批分类字典值。</summary>
    [SugarColumn(ColumnName = "category", Length = 64)]
    public string Category { get; set; } = "";
    /// <summary>绑定表单。</summary>
    [SugarColumn(ColumnName = "form_id", IsNullable = true)]
    public long? FormId { get; set; }
    /// <summary>可选打印模板。</summary>
    [SugarColumn(ColumnName = "print_template_id", IsNullable = true)]
    public long? PrintTemplateId { get; set; }
    /// <summary>启用状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>当前发布版本号。</summary>
    [SugarColumn(ColumnName = "published_version")]
    public int PublishedVersion { get; set; }
    /// <summary>说明。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>草稿节点树。</summary>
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
}
