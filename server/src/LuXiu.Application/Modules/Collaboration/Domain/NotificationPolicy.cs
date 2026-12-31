namespace LuXiu.Application;

/// <summary>投递时段、渠道、催办上限与业务范围。</summary>
public static class NotificationPolicy
{
    /// <summary>可配置的通知类型。</summary>
    public static IReadOnlyList<string> Types { get; } = Array.AsReadOnly(new[] {
        "NOTICE_APPROVAL", "NOTICE_PUBLISH", "NOTICE_RECEIPT", "TENANT_EXPIRY", "SYSTEM_ALERT" });

    /// <summary>按固定顺序枚举配置中的渠道。</summary>
    public static IEnumerable<string> Channels(NotificationRule rule)
    {
        if (rule.InboxEnabled) yield return "INBOX";
        if (rule.EmailEnabled) yield return "EMAIL";
        if (rule.WebhookEnabled) yield return "WEBHOOK";
    }

    /// <summary>校验地址结构，实际投递还必须匹配部署配置的目标来源。</summary>
    public static bool ValidUrl(string? raw) => raw is { Length: > 0 and <= 2048 } &&
        Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" &&
        uri.UserInfo.Length == 0 && uri.Host.Length > 0 && uri.Fragment.Length == 0;

    /// <summary>校验时间窗、时区、催办配置以及渠道依赖。</summary>
    public static void Validate(RuleInput input, bool configured)
    {
        Present(input.Enabled);
        Present(input.ReminderEnabled);
        var inbox = Present(input.InboxEnabled);
        var email = Present(input.EmailEnabled);
        var webhook = Present(input.WebhookEnabled);
        if (!inbox && !email && !webhook)
            throw new Fault(ErrorCodes.RuleChannelRequired);
        if (Present(input.WorkdayStartHour) < 0 || Present(input.WorkdayEndHour) > 24 || Present(input.WorkdayStartHour) >= Present(input.WorkdayEndHour))
            throw new Fault(ErrorCodes.RuleHoursInvalid);
        if (Present(input.ReminderIntervalMinutes) is < 30 or > 1440 || Present(input.DailyReminderLimit) is < 1 or > 10)
            throw new Fault(ErrorCodes.RuleReminderInvalid);
        if (string.IsNullOrWhiteSpace(input.TimeZoneId) || input.TimeZoneId.Length > 64 ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(input.TimeZoneId, out _))
            throw new Fault(ErrorCodes.RuleZoneInvalid);
        if (SecretValueService.Keep(input.WebhookUrl) ? webhook && (!configured || input.ClearWebhook) : !ValidUrl(input.WebhookUrl))
            throw new Fault(ErrorCodes.RuleWebhookInvalid);
    }

    /// <summary>只为需要用户处理的业务安排催办。</summary>
    public static DateTime? Next(NotificationRule rule, DateTimeOffset now, string kind) =>
        rule.ReminderEnabled && kind is "NOTICE_APPROVAL" or "NOTICE_RECEIPT" or "TENANT_EXPIRY"
            ? now.UtcDateTime.AddMinutes(rule.ReminderIntervalMinutes) : null;

    /// <summary>按租户所在时区判断是否暂缓，并按自然日计数。</summary>
    public static (bool Quiet, int Day, int Count) Window(NotificationRule rule, DateTimeOffset utc, Notification? row = null)
    {
        var local = TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.FindSystemTimeZoneById(rule.TimeZoneId));
        var day = local.Year * 10000 + local.Month * 100 + local.Day;
        return (local.Hour < rule.WorkdayStartHour || local.Hour >= rule.WorkdayEndHour,
            day, row?.ReminderDate == day ? row.ReminderCount ?? 0 : 0);
    }
}
