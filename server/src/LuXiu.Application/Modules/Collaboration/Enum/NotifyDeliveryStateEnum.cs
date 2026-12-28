namespace LuXiu.Application;

/// <summary>业务通知投递状态。</summary>
[DictEnum("notify_delivery_state")]
public enum NotifyDeliveryStateEnum
{
    /// <summary>等待发送。</summary>
    [Option("PENDING", "等待发送", "Pending", "info")] Pending,
    /// <summary>已发送。</summary>
    [Option("SENT", "已发送", "Sent", "primary")] Sent,
    /// <summary>已读。</summary>
    [Option("READ", "已读", "Read", "success")] Read,
    /// <summary>已结束。</summary>
    [Option("CLOSED", "已结束", "Closed", "info")] Closed,
    /// <summary>需要核对。</summary>
    [Option("ATTENTION", "需要核对", "Needs review", "danger")] Needsreview,
}
