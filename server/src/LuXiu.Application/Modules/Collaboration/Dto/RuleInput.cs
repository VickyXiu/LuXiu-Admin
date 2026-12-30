using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>通知规则编辑参数，回调地址省略或掩码保留原值，显式清空则删除。</summary>
public sealed class RuleInput
{
    // 区分未提交和显式提交的 false 或 0。外发渠道仍需显式启用。
    /// <summary>启用规则。</summary>
    [Required] public bool? Enabled { get; init; }
    /// <summary>站内投递。</summary>
    [Required] public bool? InboxEnabled { get; init; }
    /// <summary>邮件投递。</summary>
    [Required] public bool? EmailEnabled { get; init; }
    /// <summary>回调投递。</summary>
    [Required] public bool? WebhookEnabled { get; init; }
    /// <summary>受保护的回调地址。</summary>
    public string? WebhookUrl
    {
        get;
        init { field = value; ClearWebhook = string.IsNullOrWhiteSpace(value); }
    }
    internal bool ClearWebhook { get; private init; }
    /// <summary>开始小时。</summary>
    [Required] public int? WorkdayStartHour { get; init; }
    /// <summary>结束小时。</summary>
    [Required] public int? WorkdayEndHour { get; init; }
    /// <summary>开启催办。</summary>
    [Required] public bool? ReminderEnabled { get; init; }
    /// <summary>催办间隔分钟。</summary>
    [Required] public int? ReminderIntervalMinutes { get; init; }
    /// <summary>每日催办上限。</summary>
    [Required] public int? DailyReminderLimit { get; init; }
    /// <summary>投递时区。</summary>
    [Required] public string? TimeZoneId { get; init; }
    /// <summary>列表返回的当前生效规则版本。</summary>
    public int Version { get; init; }
}

/// <summary>单渠道试投递结果，仅返回安全的状态标识。</summary>
public sealed record ChannelResult(string Channel, string Status, string Message);

/// <summary>按业务类型汇总的试投递结果。</summary>
public sealed record DeliveryTest(string BusinessType, ChannelResult[] Results);

/// <summary>当前域的生效通知规则。回调地址只返回本域的掩码。</summary>
public sealed class NotificationRuleView(NotificationRule rule)
{
    /// <summary>通知业务类型，用于保存、试投递和恢复规则。</summary>
    [Required] public string BusinessType => rule.BusinessType;
    /// <summary>当前生效规则是否启用。</summary>
    public bool Enabled => rule.Enabled;
    /// <summary>是否启用站内通知。</summary>
    public bool InboxEnabled => rule.InboxEnabled;
    /// <summary>是否启用邮件通知。</summary>
    public bool EmailEnabled => rule.EmailEnabled;
    /// <summary>是否启用本域的回调。企业继承全局规则时始终关闭。</summary>
    public bool WebhookEnabled => rule.WebhookEnabled;
    /// <summary>按投递时区计算的起始小时，含该小时。</summary>
    public int WorkdayStartHour => rule.WorkdayStartHour;
    /// <summary>按投递时区计算的结束小时，不含该小时。</summary>
    public int WorkdayEndHour => rule.WorkdayEndHour;
    /// <summary>是否对待处理业务发送催办通知。</summary>
    public bool ReminderEnabled => rule.ReminderEnabled;
    /// <summary>催办间隔，单位为分钟。</summary>
    public int ReminderIntervalMinutes => rule.ReminderIntervalMinutes;
    /// <summary>每个自然日的催办次数上限。</summary>
    public int DailyReminderLimit => rule.DailyReminderLimit;
    /// <summary>确定投递时段和自然日的时区标识。</summary>
    [Required] public string TimeZoneId => rule.TimeZoneId;
    /// <summary>当前生效版本。保存时原样提交，更新冲突返回 409。</summary>
    public int Version => rule.Version;
    /// <summary>本域是否已保存回调地址。企业不继承宿主地址。</summary>
    public bool HasWebhookUrl => rule.HasWebhookUrl;
    /// <summary>已配置本域回调地址时返回掩码，否则为空。不会返回明文或密文。</summary>
    public string? WebhookUrl => rule.WebhookUrl;
    /// <summary>当前企业是否已覆盖此业务的全局通知规则。</summary>
    public bool IsOverridden => rule.IsOverridden;
    /// <summary>当前企业是否可删除覆盖并恢复最新的全局通知规则。</summary>
    public bool CanReset => rule.CanReset;
}
