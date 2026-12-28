using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>租户审批单，状态和任务变更以实例版本串行提交。</summary>
[SugarTable("oa_process_instance")]
[SugarIndex("uq_oa_instance_1", nameof(TenantId), OrderByType.Asc, nameof(SerialNo), OrderByType.Asc, true)]
[SugarIndex("ix_oa_instance_2", nameof(TenantId), OrderByType.Asc, nameof(DefinitionId), OrderByType.Asc, nameof(Status), OrderByType.Asc, false)]
[SugarIndex("ix_oa_instance_3", nameof(TenantId), OrderByType.Asc, nameof(InitiatorId), OrderByType.Asc, nameof(Status), OrderByType.Asc, false)]
public sealed class OaInstance : EntityBaseTenant
{
    /// <summary>流程标识。</summary>
    [SugarColumn(ColumnName = "definition_id")]
    public long DefinitionId { get; set; }
    /// <summary>发起时的流程版本标识。</summary>
    [SugarColumn(ColumnName = "process_version_id")]
    public long ProcessVersionId { get; set; }
    /// <summary>流程发布序号。</summary>
    [SugarColumn(ColumnName = "process_version")]
    public int ProcessVersion { get; set; }
    /// <summary>表单标识。</summary>
    [SugarColumn(ColumnName = "form_id", IsNullable = true)]
    public long? FormId { get; set; }
    /// <summary>表单发布版本。</summary>
    [SugarColumn(ColumnName = "form_version", IsNullable = true)]
    public int? FormVersion { get; set; }
    /// <summary>审批单号。</summary>
    [SugarColumn(ColumnName = "serial_no", Length = 40)]
    public string SerialNo { get; set; } = "";
    /// <summary>申请标题。</summary>
    [SugarColumn(ColumnName = "title", Length = 160)]
    public string Title { get; set; } = "";
    /// <summary>流程名称。</summary>
    [SugarColumn(ColumnName = "process_name", Length = 100)]
    public string ProcessName { get; set; } = "";
    /// <summary>审批分类。</summary>
    [SugarColumn(ColumnName = "category", Length = 64)]
    public string Category { get; set; } = "";
    /// <summary>发起人。</summary>
    [SugarColumn(ColumnName = "initiator_id")]
    public long InitiatorId { get; set; }
    /// <summary>发起人姓名。</summary>
    [SugarColumn(ColumnName = "initiator_name", Length = 100)]
    public string InitiatorName { get; set; } = "";
    /// <summary>发起组织。</summary>
    [SugarColumn(ColumnName = "initiator_org_id")]
    public long InitiatorOrgId { get; set; }
    /// <summary>RUNNING、RETURNED、APPROVED、REJECTED、WITHDRAWN 或 TERMINATED。</summary>
    [SugarColumn(ColumnName = "status", Length = 24)]
    public string Status { get; set; } = "";
    /// <summary>办结时间。</summary>
    [SugarColumn(ColumnName = "finished_at", IsNullable = true)]
    public DateTime? FinishedAt { get; set; }
    /// <summary>最近催办时间。</summary>
    [SugarColumn(ColumnName = "reminded_at", IsNullable = true)]
    public DateTime? RemindedAt { get; set; }
    /// <summary>表单原值，仅按节点权限投影。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "data_json", ColumnDataType = "longtext")]
    public string DataJson { get; set; } = "";
    /// <summary>流程执行进度与发起时的业务上下文。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "state_json", ColumnDataType = "longtext")]
    public string StateJson { get; set; } = "";
    /// <summary>FORM_SCHEMA 或 CUSTOM_ROUTE。</summary>
    [SugarColumn(ColumnName = "binding_mode", Length = 20, IsNullable = true)]
    public string? BindingMode { get; set; }
    /// <summary>外部业务类型。</summary>
    [SugarColumn(ColumnName = "business_type", Length = 64, IsNullable = true)]
    public string? BusinessType { get; set; }
    /// <summary>站内详情路由，可包含 {businessKey} 占位符。</summary>
    [SugarColumn(ColumnName = "detail_route", Length = 384, IsNullable = true)]
    public string? DetailRoute { get; set; }
    /// <summary>发起时绑定的业务主键。</summary>
    [SugarColumn(ColumnName = "business_key", Length = 128, IsNullable = true)]
    public string? BusinessKey { get; set; }
    /// <summary>父申请标识。</summary>
    [SugarColumn(ColumnName = "parent_instance_id", IsNullable = true)]
    public long? ParentInstanceId { get; set; }
    /// <summary>父申请中的子流程节点。</summary>
    [SugarColumn(ColumnName = "parent_node_key", Length = 64, IsNullable = true)]
    public string? ParentNodeKey { get; set; }
}
