namespace LuXiu.Application;

/// <summary>可操作的审批任务，含委派和加签子任务。</summary>
[SugarTable("oa_process_task")]
[SugarIndex("ix_oa_task_1", nameof(TenantId), OrderByType.Asc, nameof(AssigneeId), OrderByType.Asc, nameof(Status), OrderByType.Asc, false)]
[SugarIndex("ix_oa_task_2", nameof(TenantId), OrderByType.Asc, nameof(InstanceId), OrderByType.Asc, nameof(BatchId), OrderByType.Asc, false)]
[SugarIndex("ix_oa_task_due", nameof(TenantId), OrderByType.Asc, nameof(Status), OrderByType.Asc, nameof(DueAt), OrderByType.Asc, false)]
public sealed class OaTask : EntityBaseTenant
{
    /// <summary>审批单标识。</summary>
    [SugarColumn(ColumnName = "instance_id")]
    public long InstanceId { get; set; }
    /// <summary>节点本轮执行批次。</summary>
    [SugarColumn(ColumnName = "batch_id")]
    public long BatchId { get; set; }
    /// <summary>审批节点。</summary>
    [SugarColumn(ColumnName = "node_key", Length = 64)]
    public string NodeKey { get; set; } = "";
    /// <summary>节点名称。</summary>
    [SugarColumn(ColumnName = "node_name", Length = 100)]
    public string NodeName { get; set; } = "";
    /// <summary>APPROVAL、DELEGATE、PRE_SIGN或POST_SIGN。</summary>
    [SugarColumn(ColumnName = "kind", Length = 24)]
    public string Kind { get; set; } = "";
    /// <summary>加签或委派的原始任务。</summary>
    [SugarColumn(ColumnName = "parent_task_id", IsNullable = true)]
    public long? ParentTaskId { get; set; }
    /// <summary>节点内办理顺序。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>指派对象。</summary>
    [SugarColumn(ColumnName = "original_user_id")]
    public long OriginalUserId { get; set; }
    /// <summary>实际办理人。</summary>
    [SugarColumn(ColumnName = "assignee_id")]
    public long AssigneeId { get; set; }
    /// <summary>办理人姓名。</summary>
    [SugarColumn(ColumnName = "assignee_name", Length = 100)]
    public string AssigneeName { get; set; } = "";
    /// <summary>WAITING、PENDING、BLOCKED、AFTER、APPROVED、REJECTED、RETURNED、REMOVED或CANCELLED。</summary>
    [SugarColumn(ColumnName = "status", Length = 24)]
    public string Status { get; set; } = "";
    /// <summary>首次进入待办的时间。未轮到就被取消的任务不赋予查看权。</summary>
    [SugarColumn(ColumnName = "activated_at", IsNullable = true)]
    public DateTime? ActivatedAt { get; set; }
    /// <summary>处理时间。</summary>
    [SugarColumn(ColumnName = "finished_at", IsNullable = true)]
    public DateTime? FinishedAt { get; set; }
    /// <summary>候选人池的签收时间。未签收的候选人不能直接办理。</summary>
    [SugarColumn(ColumnName = "claimed_at", IsNullable = true)]
    public DateTime? ClaimedAt { get; set; }
    /// <summary>候选池状态，OPEN 可签收，CLAIMED 已签收，RESERVED 已由他人签收。</summary>
    [SugarColumn(ColumnName = "claim_state", Length = 16, IsNullable = true)]
    public string? ClaimState { get; set; }
    /// <summary>本次待办的 UTC 截止时间。</summary>
    [SugarColumn(ColumnName = "due_at", IsNullable = true)]
    public DateTime? DueAt { get; set; }
    /// <summary>已执行超时策略的时间。</summary>
    [SugarColumn(ColumnName = "timeout_at", IsNullable = true)]
    public DateTime? TimeoutAt { get; set; }
}
