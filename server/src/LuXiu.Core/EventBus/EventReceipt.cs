namespace LuXiu.Core;

/// <summary>消费者幂等凭据，与业务处理在同一事务中提交。主键使用原始 CAP 消息标识。</summary>
[SugarTable("sys_event_receipt")]
[SugarIndex("ix_event_receipt_handled", nameof(HandledAt), OrderByType.Asc, false)]
public sealed class EventReceipt : EntityBaseTenantId
{
    /// <summary>处理时间。</summary>
    [SugarColumn(ColumnName = "handled_at")]
    public DateTime HandledAt { get; set; }
}
