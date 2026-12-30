namespace LuXiu.Application;

/// <summary>仅在当前租户读取和修改规则。</summary>
public sealed class NotificationRules(Access access, SecretValues secrets, ChannelRouter router, TimeProvider clock,
    Parameters parameters)
{
    private Store Store => access.Current;
    internal static string Purpose(long tenant, string type) => $"Webhook:{tenant}:{type}";

    internal static NotificationRule Initial(IConfiguration cfg, long tenantId, string kind)
    {
        var initial = cfg.GetSection("Notifications:InitialRule");
        var start = initial.SeedNumber("WorkdayStartHour", 0, 0, 23);
        return new NotificationRule
        {
            TenantId = tenantId, BusinessType = kind, Enabled = initial.SeedSwitch("Enabled", true),
            InboxEnabled = true,
            EmailEnabled = kind == "TENANT_EXPIRY", // 到期提醒另按平台与租户计划裁剪。
            WorkdayStartHour = start, WorkdayEndHour = initial.SeedNumber("WorkdayEndHour", 24, start + 1, 24),
            ReminderIntervalMinutes = initial.SeedNumber("ReminderIntervalMinutes", 60, 30, 1440),
            DailyReminderLimit = initial.SeedNumber("DailyReminderLimit", 3, 1, 10),
            TimeZoneId = initial["TimeZoneId"] == null ? "Asia/Shanghai" : initial.Zone("TimeZoneId").Id
        };
    }

    internal static NotificationRule? Get(Store store, string kind)
    {
        if (!NotificationPolicy.Types.Contains(kind)) throw new Fault(ErrorCodes.RuleTypeInvalid);
        return store.Rows<NotificationRule>().First(r => r.BusinessType == kind);
    }

    /// <summary>未配置的业务只提供类型，不生成投递策略。</summary>
    public NotificationRuleView[] List()
    {
        var rules = Store.Rows<NotificationRule>().ToList().ToDictionary(r => r.BusinessType);
        return NotificationPolicy.Types.Select(kind =>
            new NotificationRuleView(kind, rules.GetValueOrDefault(kind))).ToArray();
    }

    /// <summary>保存规则，回调地址使用独立租户和业务用途加密。</summary>
    public NotificationRule Save(string kind, RuleInput input)
    {
        var row = Get(Store, kind) ?? new NotificationRule { TenantId = Store.TenantId, BusinessType = kind };
        NotificationPolicy.Validate(input, row.HasWebhookUrl);
        if (input.Version.HasValue && row.Version != input.Version) throw Fault.Conflict();
        row.Enabled = Present(input.Enabled);
        row.InboxEnabled = Present(input.InboxEnabled);
        row.EmailEnabled = Present(input.EmailEnabled);
        row.WebhookEnabled = Present(input.WebhookEnabled);
        row.EncryptedWebhook = input.ClearWebhook ? "" : secrets.Protect(Purpose(Store.TenantId, kind), input.WebhookUrl, row.EncryptedWebhook);
        row.WorkdayStartHour = Present(input.WorkdayStartHour);
        row.WorkdayEndHour = Present(input.WorkdayEndHour);
        row.TimeZoneId = Required(input.TimeZoneId, 64);
        row.ReminderEnabled = Present(input.ReminderEnabled);
        row.ReminderIntervalMinutes = Present(input.ReminderIntervalMinutes);
        row.DailyReminderLimit = Present(input.DailyReminderLimit);
        if (row.Id != 0) return Store.Save(row, input.Version);
        row.Version = 1;
        return Store.Add(row);
    }

    /// <summary>按当前账号信息逐渠道试投递，不改变业务待办。</summary>
    public async Task<DeliveryTest> Test(string kind, CancellationToken cancellation)
    {
        var rule = Get(Store, kind) ?? throw Fault.Missing();
        var title = $"{parameters.BrandTitle(access.Tenant)} · {kind}";
        var results = new List<ChannelResult>();
        foreach (var channel in NotificationPolicy.Channels(rule))
        {
            var status = !rule.Enabled ? "DISABLED" : NotificationPolicy.Window(rule, clock.GetUtcNow()).Quiet
                ? "QUIET_HOURS" : await router.Send(rule, channel, access.User, title, "/messages", cancellation);
            results.Add(new(channel, status, status));
        }
        return new(kind, results.ToArray());
    }
}
