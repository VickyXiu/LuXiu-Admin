namespace LuXiu.Application;

/// <summary>按业务类型读取生效通知规则，企业仅保存自己的覆盖。</summary>
public sealed class NotificationRuleService(Access access, SecretValueService secrets, NotificationChannelService router, TimeProvider clock,
    ParameterService parameters, IDistributedLock locks)
{
    private Store Store => access.Current;
    internal static string Purpose(long tenant, string type) => $"Webhook:{tenant}:{type}";

    internal static NotificationRule Initial(IConfiguration cfg, long tenantId, string kind)
    {
        var initial = cfg.GetSection("Notifications:InitialRule");
        var start = initial.SeedNumber("WorkdayStartHour", 0, 0, 23);
        return new NotificationRule
        {
            Id = SeedId.For<NotificationRule>(kind), TenantId = tenantId, BusinessType = kind,
            Enabled = initial.SeedSwitch("Enabled", true),
            InboxEnabled = true,
            EmailEnabled = kind == "TENANT_EXPIRY", // 到期提醒另按宿主与企业计划裁剪。
            WorkdayStartHour = start, WorkdayEndHour = initial.SeedNumber("WorkdayEndHour", 24, start + 1, 24),
            ReminderIntervalMinutes = initial.SeedNumber("ReminderIntervalMinutes", 60, 30, 1440),
            DailyReminderLimit = initial.SeedNumber("DailyReminderLimit", 3, 1, 10),
            TimeZoneId = initial["TimeZoneId"] == null ? "Asia/Shanghai" : initial.Zone("TimeZoneId").Id
        };
    }

    internal static NotificationRule? Get(Store store, string kind)
    {
        if (!NotificationPolicy.Types.Contains(kind)) throw new Fault(ErrorCodes.RuleTypeInvalid);
        return store.Effective<NotificationRule>(r => r.BusinessType == kind).SingleOrDefault();
    }

    /// <summary>按内置业务顺序返回当前域生效的规则。</summary>
    public NotificationRuleView[] List()
    {
        var rules = Store.Effective<NotificationRule>().ToDictionary(r => r.BusinessType);
        return NotificationPolicy.Types.Where(rules.ContainsKey).Select(kind => new NotificationRuleView(rules[kind])).ToArray();
    }

    // 同一企业的首次覆盖和恢复也必须互斥，避免并发插入触发唯一索引错误。
    private ILockLease Acquire(string kind) =>
        locks.TryAcquire($"notification-rule:{Store.Owner}:{kind}") ?? throw Fault.Conflict();

    /// <summary>按生效版本保存规则，回调地址仅使用当前域和业务类型加密。</summary>
    public NotificationRuleView Save(string kind, RuleInput input)
    {
        using var lease = Acquire(kind);
        var row = Get(Store, kind) ?? throw Fault.Missing();
        if (row.Version != input.Version) throw Fault.Conflict();
        NotificationPolicy.Validate(input, row.HasWebhookUrl);
        row.Enabled = Present(input.Enabled);
        row.InboxEnabled = Present(input.InboxEnabled);
        row.EmailEnabled = Present(input.EmailEnabled);
        row.WebhookEnabled = Present(input.WebhookEnabled);
        row.EncryptedWebhook = input.ClearWebhook ? "" : secrets.Protect(Purpose(Store.Owner, kind), input.WebhookUrl, row.EncryptedWebhook);
        row.WorkdayStartHour = Present(input.WorkdayStartHour);
        row.WorkdayEndHour = Present(input.WorkdayEndHour);
        row.TimeZoneId = Required(input.TimeZoneId, 64);
        row.ReminderEnabled = Present(input.ReminderEnabled);
        row.ReminderIntervalMinutes = Present(input.ReminderIntervalMinutes);
        row.DailyReminderLimit = Present(input.DailyReminderLimit);
        return new NotificationRuleView(Store.SaveSetting(row, input.Version));
    }

    /// <summary>仅移除当前企业的覆盖，重新读取最新的全局规则。</summary>
    public NotificationRuleView Reset(string kind)
    {
        using var lease = Acquire(kind);
        var row = Get(Store, kind) ?? throw Fault.Missing();
        Store.Reset(row);
        return new NotificationRuleView(Get(Store, kind) ?? throw Fault.Missing());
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
