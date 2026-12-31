namespace LuXiu.Application;

/// <summary>用户业务通知的投递、阅读与办结状态。</summary>
[SugarTable("sys_notification")]
[SugarIndex("ix_notification_tenant_recipient_state", nameof(TenantId), OrderByType.Asc, nameof(RecipientId), OrderByType.Asc, nameof(DeliveryState), OrderByType.Asc, false)]
public sealed class Notification : EntityBaseTenant
{
    /// <summary>接收人标识。</summary>
    [SugarColumn(ColumnName = "recipient_id")]
    public long RecipientId { get; set; }
    /// <summary>业务类型。</summary>
    [SugarColumn(ColumnName = "business_type", Length = 32)]
    public string BusinessType { get; set; } = "";
    /// <summary>业务记录标识。</summary>
    [SugarColumn(ColumnName = "business_id")]
    public long BusinessId { get; set; }
    /// <summary>触发通知的业务版本。</summary>
    [SugarColumn(ColumnName = "business_version")]
    public int BusinessVersion { get; set; }
    /// <summary>标题。</summary>
    [SugarColumn(ColumnName = "title", Length = 200)]
    public string Title { get; set; } = "";
    /// <summary>汇总信息。</summary>
    [SugarColumn(ColumnName = "summary", ColumnDataType = "text")]
    public string Summary { get; set; } = "";
    /// <summary>投递渠道。</summary>
    [SugarColumn(ColumnName = "channel", Length = 16)]
    public string Channel { get; set; } = "INBOX";
    /// <summary>通知投递状态。</summary>
    [SugarColumn(ColumnName = "delivery_state", Length = 16)]
    public string DeliveryState { get; set; } = "PENDING";
    /// <summary>关联业务是否已办结。</summary>
    [SugarColumn(ColumnName = "business_closed")]
    public bool BusinessClosed { get; set; }
    /// <summary>业务跳转路径。</summary>
    [SugarColumn(ColumnName = "target_path", Length = 200)]
    public string TargetPath { get; set; } = "";
    /// <summary>阅读时间。</summary>
    [SugarColumn(ColumnName = "read_at", IsNullable = true)]
    public DateTime? ReadAt { get; set; }
    /// <summary>业务办结时间。</summary>
    [SugarColumn(ColumnName = "closed_at", IsNullable = true)]
    public DateTime? ClosedAt { get; set; }
    /// <summary>待处理的投递或下次催办时间（UTC）。</summary>
    [SugarColumn(ColumnName = "next_attempt_at", IsNullable = true)]
    public DateTime? NextAttemptAt { get; set; }
    /// <summary>催办本地日期。</summary>
    [SugarColumn(ColumnName = "reminder_date", IsNullable = true)]
    public int? ReminderDate { get; set; }
    /// <summary>当日催办次数。</summary>
    [SugarColumn(ColumnName = "reminder_count", IsNullable = true)]
    public int? ReminderCount { get; set; }
    /// <summary>延迟投递后仍需人工关注。</summary>
    [SugarColumn(ColumnName = "requires_attention", IsNullable = true)]
    public bool? RequiresAttention { get; set; }
    /// <summary>最近一次投递结果。</summary>
    [SugarColumn(ColumnName = "last_result", IsNullable = true)]
    public string? LastResult { get; set; }
    /// <summary>旧消息分类。</summary>
    [SugarColumn(IsIgnore = true)]
    public string Category => NotificationService.Category(BusinessType);
    /// <summary>跳转业务类型。</summary>
    [SugarColumn(IsIgnore = true)]
    public string TargetType => BusinessType;
    /// <summary>跳转业务编号。</summary>
    [SugarColumn(IsIgnore = true)]
    public long TargetId => BusinessId;
}
