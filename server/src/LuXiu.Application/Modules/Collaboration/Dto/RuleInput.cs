using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>通知规则编辑参数，回调地址留空保留原值。</summary>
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
    public string? WebhookUrl { get; init; }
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
    /// <summary>乐观锁版本。</summary>
    public int? Version { get; init; }
}

/// <summary>单渠道试投递结果，仅返回安全的状态标识。</summary>
public sealed record ChannelResult(string Channel, string Status, string Message);

/// <summary>按业务类型汇总的试投递结果。</summary>
public sealed record DeliveryTest(string BusinessType, ChannelResult[] Results);
