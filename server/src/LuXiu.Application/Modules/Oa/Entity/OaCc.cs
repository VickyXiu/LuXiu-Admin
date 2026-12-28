namespace LuXiu.Application;

/// <summary>节点抄送及个人阅读状态。</summary>
[SugarTable("oa_process_cc")]
[SugarIndex("uq_oa_cc_1", nameof(TenantId), OrderByType.Asc, nameof(BatchId), OrderByType.Asc, nameof(RecipientId), OrderByType.Asc, true)]
[SugarIndex("ix_oa_cc_2", nameof(TenantId), OrderByType.Asc, nameof(RecipientId), OrderByType.Asc, nameof(ReadAt), OrderByType.Asc, false)]
[SugarIndex("ix_oa_cc_3", nameof(TenantId), OrderByType.Asc, nameof(InstanceId), OrderByType.Asc, false)]
public sealed class OaCc : EntityBaseTenant
{
    /// <summary>审批单标识。</summary>
    [SugarColumn(ColumnName = "instance_id")]
    public long InstanceId { get; set; }
    /// <summary>节点执行批次。</summary>
    [SugarColumn(ColumnName = "batch_id")]
    public long BatchId { get; set; }
    /// <summary>所在节点。</summary>
    [SugarColumn(ColumnName = "node_key", Length = 64)]
    public string NodeKey { get; set; } = "";
    /// <summary>接收人。</summary>
    [SugarColumn(ColumnName = "recipient_id")]
    public long RecipientId { get; set; }
    /// <summary>阅读时间。</summary>
    [SugarColumn(ColumnName = "read_at", IsNullable = true)]
    public DateTime? ReadAt { get; set; }
    /// <summary>抄送时的接收人姓名。</summary>
    [SugarColumn(ColumnName = "recipient_name", Length = 100, IsNullable = true)]
    public string? RecipientName { get; set; }
}
