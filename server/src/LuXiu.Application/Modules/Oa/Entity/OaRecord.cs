using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>只追加的审批操作历史。</summary>
[SugarTable("oa_process_record")]
[SugarIndex("ix_oa_record_1", nameof(TenantId), OrderByType.Asc, nameof(InstanceId), OrderByType.Asc, nameof(Id), OrderByType.Asc, false)]
[SugarIndex("ix_oa_record_2", nameof(TenantId), OrderByType.Asc, nameof(OperatorId), OrderByType.Asc, nameof(InstanceId), OrderByType.Asc, false)]
public sealed class OaRecord : EntityBaseTenant
{
    /// <summary>审批单标识。</summary>
    [SugarColumn(ColumnName = "instance_id")]
    public long InstanceId { get; set; }
    /// <summary>对应任务。</summary>
    [SugarColumn(ColumnName = "task_id", IsNullable = true)]
    public long? TaskId { get; set; }
    /// <summary>节点标识。</summary>
    [SugarColumn(ColumnName = "node_key", Length = 64)]
    public string NodeKey { get; set; } = "";
    /// <summary>审批动作。</summary>
    [SugarColumn(ColumnName = "action", Length = 32)]
    public string Action { get; set; } = "";
    /// <summary>操作账号。</summary>
    [SugarColumn(ColumnName = "operator_id")]
    public long OperatorId { get; set; }
    /// <summary>操作人。</summary>
    [SugarColumn(ColumnName = "operator_name", Length = 100)]
    public string OperatorName { get; set; } = "";
    /// <summary>接收人或操作对象。</summary>
    [SugarColumn(ColumnName = "target_user_id", IsNullable = true)]
    public long? TargetUserId { get; set; }
    /// <summary>退回目标。</summary>
    [SugarColumn(ColumnName = "target_node_key", Length = 64, IsNullable = true)]
    public string? TargetNodeKey { get; set; }
    /// <summary>办理意见。</summary>
    [SugarColumn(ColumnName = "comment", Length = 1000)]
    public string Comment { get; set; } = "";
    /// <summary>接收人或操作对象姓名。</summary>
    [SugarColumn(ColumnName = "target_user_name", Length = 100, IsNullable = true)]
    public string? TargetUserName { get; set; }
    /// <summary>办理时附加的文件标识。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "attachment_ids", Length = 512, IsNullable = true)]
    public string? AttachmentIdsJson { get; set; }
    /// <summary>审批佐证文件标识列表。</summary>
    [SugarColumn(IsIgnore = true)]
    public long[] AttachmentIds => AttachmentIdsJson == null ? [] : OaFlowService.Read<long[]>(AttachmentIdsJson);
    /// <summary>手写签名图片标识。</summary>
    [SugarColumn(ColumnName = "signature_file_id", IsNullable = true)]
    public long? SignatureFileId { get; set; }
}
