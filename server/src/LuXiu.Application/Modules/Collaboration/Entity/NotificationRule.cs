using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>按业务类型定义的全局通知规则及企业覆盖。</summary>
[SugarTable("sys_notification_rule")]
[SugarIndex("ux_notification_rule_tenant_type", nameof(TenantId), OrderByType.Asc, nameof(BusinessType), OrderByType.Asc, true)]
public sealed class NotificationRule : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => BusinessType;

    /// <inheritdoc/>
    public override void ClearHostOnlyFields()
    {
        EncryptedWebhook = "";
        WebhookEnabled = false;
    }

    /// <summary>业务类型。</summary>
    [SugarColumn(ColumnName = "business_type", Length = 32)]
    public string BusinessType { get; set; } = "";
    /// <summary>启用规则。</summary>
    [SugarColumn(ColumnName = "enabled")]
    public bool Enabled { get; set; }
    /// <summary>站内投递。</summary>
    [SugarColumn(ColumnName = "inbox_enabled")]
    public bool InboxEnabled { get; set; }
    /// <summary>邮件投递。</summary>
    [SugarColumn(ColumnName = "email_enabled")]
    public bool EmailEnabled { get; set; }
    /// <summary>回调投递。</summary>
    [SugarColumn(ColumnName = "webhook_enabled")]
    public bool WebhookEnabled { get; set; }
    /// <summary>受保护的回调地址。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "webhook_url", ColumnDataType = "text")]
    public string EncryptedWebhook { get; set; } = "";
    /// <summary>开始小时。</summary>
    [SugarColumn(ColumnName = "workday_start_hour")]
    public int WorkdayStartHour { get; set; }
    /// <summary>结束小时。</summary>
    [SugarColumn(ColumnName = "workday_end_hour")]
    public int WorkdayEndHour { get; set; }
    /// <summary>开启催办。</summary>
    [SugarColumn(ColumnName = "reminder_enabled")]
    public bool ReminderEnabled { get; set; }
    /// <summary>催办间隔分钟。</summary>
    [SugarColumn(ColumnName = "reminder_interval_minutes")]
    public int ReminderIntervalMinutes { get; set; }
    /// <summary>每日催办上限。</summary>
    [SugarColumn(ColumnName = "daily_reminder_limit")]
    public int DailyReminderLimit { get; set; }
    /// <summary>投递时区。</summary>
    [SugarColumn(ColumnName = "time_zone_id", Length = 64)]
    public string TimeZoneId { get; set; } = "";
    /// <summary>是否已设置回调地址。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasWebhookUrl => EncryptedWebhook.Length > 0;
    /// <summary>回调地址掩码。</summary>
    [SugarColumn(IsIgnore = true)] public string? WebhookUrl => HasWebhookUrl ? "******" : null;
}
