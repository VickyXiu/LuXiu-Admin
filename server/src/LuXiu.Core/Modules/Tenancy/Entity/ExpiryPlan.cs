namespace LuXiu.Core;

/// <summary>企业到期提醒计划。</summary>
[SugarTable("sys_expiry_plan")]
[SugarIndex("uq_expiry_tenant", nameof(TenantId), OrderByType.Asc, true)]
public sealed class ExpiryPlan : EntityBase
{
    /// <summary>企业编号。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
    /// <summary>按天提前的触发点。</summary>
    [SugarColumn(ColumnName = "days", IsJson = true, ColumnDataType = "text")]
    public int[] Days { get; set; } = [];
    /// <summary>企业渠道。</summary>
    [SugarColumn(ColumnName = "channel", Length = 16)]
    public string Channel { get; set; } = "";
    /// <summary>系统管理员接收渠道。</summary>
    [SugarColumn(ColumnName = "system_channel", Length = 16)]
    public string SystemChannel { get; set; } = "";
}

/// <summary>按企业、截止时间、提前天数和接收域去重的提醒批次。</summary>
[SugarTable("sys_expiry_delivery")]
[SugarIndex("uq_expiry_event", nameof(EventKey), OrderByType.Asc, true)]
public sealed class ExpiryDelivery : EntityBase
{
    /// <summary>到期企业的当前名称，企业已删除时为空。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? TenantName { get; internal set; }
    /// <summary>事件去重标识。</summary>
    [SugarColumn(ColumnName = "event_key", Length = 100)]
    public string EventKey { get; set; } = "";
    /// <summary>企业编号。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
    /// <summary>接收域。</summary>
    [SugarColumn(ColumnName = "recipient_tenant_id")]
    public long RecipientTenantId { get; set; }
    /// <summary>渠道。</summary>
    [SugarColumn(ColumnName = "channel", Length = 16)]
    public string Channel { get; set; } = "";
    /// <summary>提前天数。</summary>
    [SugarColumn(ColumnName = "days")]
    public int Days { get; set; }
    /// <summary>截止时间。</summary>
    [SugarColumn(ColumnName = "deadline")]
    public DateTime Deadline { get; set; }
    /// <summary>入队时间。</summary>
    [SugarColumn(ColumnName = "queued_at", IsNullable = true)]
    public DateTime? QueuedAt { get; set; }
}
