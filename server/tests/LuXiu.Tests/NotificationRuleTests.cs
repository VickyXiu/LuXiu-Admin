using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private static async Task<JsonNode> Rule(ApiTests client, string kind) =>
        Assert.Single((await client.Call("notification-rules")).AsArray(), r => r!["businessType"]!.ToString() == kind)!;

    private static void CheckSeedRules(JsonArray rules)
    {
        Assert.Equal(5, rules.Count);
        Assert.Equal(NotificationPolicy.Types, rules.Select(r => r!["businessType"]!.ToString()));
        foreach (var item in rules)
        {
            var rule = item!;
            CheckOverride(rule, false);
            Assert.True(rule["enabled"]!.GetValue<bool>());
            Assert.True(rule["inboxEnabled"]!.GetValue<bool>());
            Assert.Equal(rule["businessType"]!.ToString() == "TENANT_EXPIRY", rule["emailEnabled"]!.GetValue<bool>());
            Assert.False(rule["webhookEnabled"]!.GetValue<bool>());
            Assert.False(rule["hasWebhookUrl"]!.GetValue<bool>());
            Assert.Null(rule["webhookUrl"]);
            Assert.Null(rule["encryptedWebhook"]);
            Assert.Equal(0, Number(rule, "workdayStartHour"));
            Assert.Equal(24, Number(rule, "workdayEndHour"));
            Assert.Equal("Asia/Shanghai", rule["timeZoneId"]!.ToString());
            Assert.False(rule["reminderEnabled"]!.GetValue<bool>());
            Assert.Equal(60, Number(rule, "reminderIntervalMinutes"));
            Assert.Equal(3, Number(rule, "dailyReminderLimit"));
            Assert.Equal(0, Number(rule, "version"));
        }
    }

    private sealed class DeliveryStub(string channel, bool success) : INotificationChannelSender
    {
        public int Sent { get; private set; }
        public string? LastTitle { get; private set; }
        public string Channel => channel;
        public Task<bool> SendAsync(NotificationRule rule, User user, string title, string path, CancellationToken cancellation, string? body = null)
        {
            if (rule.TenantId != user.TenantId)
            {
                Assert.Equal(Store.System, rule.TenantId);
                Assert.NotEqual("WEBHOOK", Channel);
                Assert.False(rule.WebhookEnabled);
                Assert.False(rule.HasWebhookUrl);
            }
            Assert.True(DeliveryRules.Safe(path));
            Sent++;
            LastTitle = title;
            if (!success) throw new InvalidOperationException();
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task NotificationTestUsesCurrentTenantBrandThenSiteTitleThenBuiltInTitle()
    {
        var inbox = new DeliveryStub("INBOX", true);
        using var isolated = new Host { TestServices = services => services.AddSingleton<INotificationChannelSender>(inbox) };
        var probe = new ApiTests(isolated);
        using var client = probe.api;
        await probe.Login();
        var tenant = await probe.CreateTenant(2, isolated.Password);
        probe.Token(await probe.Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = isolated.Password }));

        async Task CheckTitle(string expected)
        {
            var result = await probe.Call("notification-rules/NOTICE_APPROVAL/test", method: "POST");
            Assert.Equal("SENT", Assert.Single(result["results"]!.AsArray())!["status"]!.ToString());
            Assert.Equal(expected + " · NOTICE_APPROVAL", inbox.LastTitle);
        }

        await CheckTitle("LuXiu");
        await probe.OverridePolicy("site.title", "Company Portal");
        await CheckTitle("Company Portal");
        var site = await probe.Call("site-settings");
        site = await probe.Call("site-settings", new { title = "Company Brand", version = Number(site, "version") }, method: "PUT");
        await CheckTitle("Company Brand");
        await probe.Call("site-settings", new { title = "  ", version = Number(site, "version") }, method: "PUT");
        await CheckTitle("Company Portal");
        Assert.Equal(4, inbox.Sent);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NotificationRulesProtectSecretsAndGovernActualDelivery(int isolation)
    {
        await Login();
        var tid = Id(await CreateTenant(isolation, host.Password));
        Token(await Call("auth/login", new { account = "owner", tenantId = tid, password = host.Password }));
        Assert.Contains(Flatten(await Call("menus/my")), m => m["routePath"]!.ToString() == "/notification-rules");
        const string path = "notification-rules/NOTICE_APPROVAL";
        var defaults = (await Call("notification-rules")).AsArray();
        CheckSeedRules(defaults);
        var required = new Dictionary<string, object> {
            ["enabled"] = true, ["inboxEnabled"] = true, ["emailEnabled"] = false, ["webhookEnabled"] = false,
            ["workdayStartHour"] = 0, ["workdayEndHour"] = 24, ["timeZoneId"] = "UTC",
            ["reminderEnabled"] = false, ["reminderIntervalMinutes"] = 60, ["dailyReminderLimit"] = 3
        };
        foreach (var field in required.Keys)
        {
            var incomplete = new Dictionary<string, object>(required);
            incomplete.Remove(field);
            await Call(path, incomplete, 400, "PUT");
        }
        var initial = Assert.Single((await Call(path + "/test", method: "POST"))["results"]!.AsArray())!;
        Assert.Equal("INBOX", initial["channel"]!.ToString());
        Assert.Equal("SENT", initial["status"]!.ToString());
        await Call("notification-rules/UNKNOWN", new { }, 400, "PUT");
        await Call(path, new { enabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, inboxEnabled = false }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, workdayStartHour = 12, workdayEndHour = 12 }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, dailyReminderLimit = 3, reminderIntervalMinutes = 29 }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 11 }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, timeZoneId = "Not/AZone" }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, webhookEnabled = true }, 400, "PUT");
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, webhookUrl = "ftp://invalid.example" }, 400, "PUT");
        const string url = "https://notify.example.org/hooks/approval";
        var hour = (DateTime.UtcNow.Hour + 9) % 24;
        var saved = await Call(path, new { enabled = true, inboxEnabled = true, reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, webhookUrl = url, webhookEnabled = true, emailEnabled = true,
            workdayStartHour = hour, workdayEndHour = hour + 1, timeZoneId = "UTC", version = 0 }, method: "PUT");
        CheckOverride(saved, true);
        Assert.True(saved["hasWebhookUrl"]!.GetValue<bool>());
        Assert.Equal("******", saved["webhookUrl"]!.ToString());
        Assert.DoesNotContain(url, saved.ToString());
        Assert.Null(saved["encryptedWebhook"]);
        await Call(path, new { enabled = true, inboxEnabled = true, emailEnabled = false, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, version = 0 }, 409, "PUT");
        var quiet = await Call(path + "/test", method: "POST");
        Assert.Equal(3, quiet["results"]!.AsArray().Count);
        Assert.All(quiet["results"]!.AsArray(), r => Assert.Equal("QUIET_HOURS", r!["status"]!.ToString()));

        using var scope = host.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(tid)));
        if (host.UseMySql)
        {
            Assert.Equal(SqlSugar.DbType.MySql, store.Db.CurrentConnectionConfig.DbType);
            if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") != null)
            {
                Assert.IsType<RedisSessions>(sp.GetRequiredService<ISessions>());
                var mux = sp.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
                Assert.True(mux.GetDatabase().KeyExists(host.RedisNamespace + ":active-users"));
                if (Environment.GetEnvironmentVariable("LUXIU_OPENAPI_OUTPUT") is { Length: > 0 } output)
                {
                    var evidence = new
                    {
                        isolation,
                        mysql = store.Db.Ado.GetString("SELECT VERSION()"),
                        main = db.Main.Db.Ado.GetString("SELECT DATABASE()"),
                        current = store.Db.Ado.GetString("SELECT DATABASE()"),
                        tables = store.Db.DbMaintenance.GetTableInfoList(false).Select(x => x.Name).ToList(),
                        redis = mux.GetServer(mux.GetEndPoints().First()).Version.ToString(),
                        redisNamespace = host.RedisNamespace
                    };
                    await File.WriteAllTextAsync(Path.Combine(Path.GetDirectoryName(output)!, $"environment-{isolation}.json"),
                        System.Text.Json.JsonSerializer.Serialize(evidence));
                }
            }
        }
        var cipher = store.Rows<NotificationRule>().ToList().Single(r => !string.IsNullOrEmpty(r.EncryptedWebhook)).EncryptedWebhook;
        Assert.NotEmpty(cipher);
        Assert.DoesNotContain(url, cipher);
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Meeting", content = "A" }, 201);
        Assert.Equal(1, await Pending());
        Assert.Equal(0, Number(await Call("notifications/unread-count"), "unreadCount"));
        Assert.Equal(3, store.Rows<Notification>().Count(n => n.DeliveryState == "PENDING"));
        var updated = await Call(path, new { enabled = true, inboxEnabled = true, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", webhookUrl = "******", webhookEnabled = true, emailEnabled = true,
            reminderEnabled = true, reminderIntervalMinutes = 30, dailyReminderLimit = 1,
            version = Number(saved, "version") }, method: "PUT");
        Assert.Equal(cipher, store.Rows<NotificationRule>().ToList().Single(r => !string.IsNullOrEmpty(r.EncryptedWebhook)).EncryptedWebhook);
        var probe = (await Call(path + "/test", method: "POST"))["results"]!.AsArray();
        Assert.Equal(new[] { "SENT", "ATTENTION", "ATTENTION" }, probe.Select(r => r!["status"]!.ToString()));
        var email = new DeliveryStub("EMAIL", true);
        var hook = new DeliveryStub("WEBHOOK", false);
        var clock = new TestClock { Offset = TimeSpan.FromMinutes(1) };
        var router = new NotificationChannelService([new InboxChannelService(), email, hook],
            sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        var dispatcher = ActivatorUtilities.CreateInstance<NotificationDeliveryJob>(sp, clock, router);
        await dispatcher.Dispatch(store, default);
        var rows = store.Rows<Notification>().ToList().ToDictionary(n => n.Channel);
        Assert.Equal("SENT", rows["INBOX"].DeliveryState);
        Assert.Equal("SENT", rows["EMAIL"].DeliveryState);
        Assert.Equal("ATTENTION", rows["WEBHOOK"].DeliveryState);
        Assert.Equal(1, Number(await Call("notifications/unread-count"), "unreadCount"));
        Assert.Equal(1, Number(await Call("notifications"), "total"));
        await dispatcher.Dispatch(store, default);
        Assert.Equal(1, email.Sent);
        clock.Offset += TimeSpan.FromMinutes(31);
        await dispatcher.Dispatch(store, default);
        Assert.Equal(2, email.Sent);
        Assert.Equal(1, hook.Sent);
        await Call("notifications/read-all", method: "POST");
        Assert.Equal("READ", store.Get<Notification>(rows["INBOX"].Id).DeliveryState);
        Assert.Equal(1, await Pending());
        await Call("notices/" + Id(draft), method: "DELETE");
        Assert.Equal(3, store.Rows<Notification>().Count(n => n.DeliveryState == "CLOSED"));
        clock.Offset += TimeSpan.FromDays(1);
        await dispatcher.Dispatch(store, default);
        Assert.Equal(2, email.Sent);
        required["version"] = Number(updated, "version");
        required["webhookUrl"] = isolation == 1 ? "" : null!;
        var cleared = await Call(path, required, method: "PUT");
        Assert.False(cleared["hasWebhookUrl"]!.GetValue<bool>());
    }

    [Fact]
    public async Task NotificationRuleResetRequiresSettingsManagement()
    {
        const string path = "notification-rules/NOTICE_APPROVAL";
        await Call(path + "/reset", status: 401, method: "POST");
        var tenantId = Id(await NewOwner());
        var existing = await Rule(this, "NOTICE_APPROVAL");
        existing["dailyReminderLimit"] = 4;
        CheckOverride(await Call(path, existing, method: "PUT"), true);
        var role = await Call("roles", new { code = "reader", name = "Reader", sortNo = 0,
            dataScope = 4, status = 1, permissionCodes = new[] { "settings.view" } }, 201);
        await Call("users", new { account = "reader", realName = "Reader", posId = await CreatePosition(),
            roleIds = new[] { Id(role) }, initialPassword = host.Password, sortNo = 0,
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME", status = 1 }, 201);
        Token(await Call("auth/login", new { tenantId, account = "reader", password = host.Password }));
        var rule = await Rule(this, "NOTICE_APPROVAL");
        await Call(path + "/reset", status: 403, method: "POST");
        await Call(path + "/test", status: 403, method: "POST");
        await Call(path, rule, 403, "PUT");
        CheckOverride(await Rule(this, "NOTICE_APPROVAL"), true);
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        CheckOverride(await Call(path + "/reset", method: "POST"), false);
        await Call(path + "/reset", status: 403, method: "POST");
        await Call("notification-rules/UNKNOWN/reset", status: 400, method: "POST");
    }

    [Fact]
    public async Task InheritedRulesNeverExposeCopyOrDispatchTheHostWebhook()
    {
        const string kind = "SYSTEM_ALERT";
        const string path = "notification-rules/" + kind;
        const string hostUrl = "https://host.example.invalid/hooks/alert";
        var hook = new DeliveryStub("WEBHOOK", true);
        using var isolated = new Host { TestServices = services => services.AddSingleton<INotificationChannelSender>(hook) };
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var secrets = services.GetRequiredService<SecretValueService>();
        var inbox = services.GetRequiredService<InboxService>();
        var dispatcher = ActivatorUtilities.CreateInstance<NotificationDeliveryJob>(services,
            new TestClock { Offset = TimeSpan.FromMinutes(1) });
        await system.Login();
        var global = await Rule(system, kind);
        global["webhookEnabled"] = true;
        global["webhookUrl"] = hostUrl;
        var saved = await system.Call(path, global, method: "PUT");
        CheckOverride(saved, false);
        Assert.Equal("******", saved["webhookUrl"]!.ToString());
        Assert.DoesNotContain(hostUrl, saved.ToString());
        var hostRule = NotificationRuleService.Get(db.Main, kind)!;
        Assert.Equal(hostUrl, secrets.Reveal(NotificationRuleService.Purpose(Store.System, kind), hostRule.EncryptedWebhook));
        await system.Call(path + "/test", method: "POST");
        Assert.Equal(1, hook.Sent);

        static void NoWebhook(JsonNode view)
        {
            Assert.False(view["webhookEnabled"]!.GetValue<bool>());
            Assert.False(view["hasWebhookUrl"]!.GetValue<bool>());
            Assert.Null(view["webhookUrl"]);
            Assert.False(view.AsObject().ContainsKey("encryptedWebhook"));
        }

        foreach (var mode in new[] { 1, 2 })
        {
            var (client, store) = await OpenCompany(isolated, system, db, mode);
            using var companyHttp = client.api;
            var owner = store.Rows<User>().Single(u => u.AccountType == 888);
            void Queue() => store.Atomic(() => { inbox.Locked(store, owner); return true; });
            var count = hook.Sent;
            var inherited = await Rule(client, kind);
            CheckOverride(inherited, false);
            NoWebhook(inherited);
            foreach (var rule in new[] { NotificationRuleService.Get(store, kind)!, store.Setting<NotificationRule>(hostRule.Id) })
            {
                Assert.Equal(Store.System, rule.TenantId);
                Assert.False(rule.WebhookEnabled);
                Assert.Empty(rule.EncryptedWebhook);
                Assert.False(rule.HasWebhookUrl);
            }
            var channel = Assert.Single((await client.Call(path + "/test", method: "POST"))["results"]!.AsArray())!;
            Assert.Equal("INBOX", channel["channel"]!.ToString());
            Assert.Equal("SENT", channel["status"]!.ToString());
            Queue();
            Assert.Equal("INBOX", Assert.Single(store.Rows<Notification>().ToList()).Channel);
            await dispatcher.Dispatch(store, default);
            Assert.Equal(count, hook.Sent);
            Assert.Empty(store.Rows<NotificationRule>().ToList());

            // 即使提交宿主视图中的掩码，也不能启用或保留宿主密文。
            inherited["webhookEnabled"] = true;
            inherited["webhookUrl"] = "******";
            await client.Call(path, inherited, 400, "PUT");
            inherited["webhookEnabled"] = false;
            if (mode == 2) inherited.AsObject().Remove("webhookUrl");
            var local = await client.Call(path, inherited, method: "PUT");
            CheckOverride(local, true);
            NoWebhook(local);
            Assert.Empty(Assert.Single(store.Rows<NotificationRule>().ToList()).EncryptedWebhook);
            CheckOverride(await client.Call(path + "/reset", method: "POST"), false);

            var ownUrl = $"https://company-{mode}.example.invalid/notify";
            local = await Rule(client, kind);
            local["webhookEnabled"] = true;
            local["webhookUrl"] = ownUrl;
            var own = await client.Call(path, local, method: "PUT");
            CheckOverride(own, true);
            Assert.Equal("******", own["webhookUrl"]!.ToString());
            Assert.DoesNotContain(ownUrl, own.ToString());
            var stored = Assert.Single(store.Rows<NotificationRule>().ToList());
            Assert.Equal(store.Owner, stored.TenantId);
            Assert.NotEqual(hostRule.EncryptedWebhook, stored.EncryptedWebhook);
            Assert.Equal(ownUrl, secrets.Reveal(NotificationRuleService.Purpose(store.Owner, kind), stored.EncryptedWebhook));
            Assert.Throws<System.Security.Cryptography.CryptographicException>(() =>
                secrets.Reveal(NotificationRuleService.Purpose(Store.System, kind), stored.EncryptedWebhook));
            await client.Call(path + "/test", method: "POST");
            Assert.Equal(count + 1, hook.Sent);
            Queue();
            await dispatcher.Dispatch(store, default);
            Assert.Equal(count + 2, hook.Sent);
            var delivered = store.Rows<Notification>().Single(n => n.Channel == "WEBHOOK");
            Assert.Equal("SENT", delivered.LastResult);
            Assert.Equal("ATTENTION", delivered.DeliveryState); // 账号锁定告警仍需管理员关注。

            // 恢复前已入队的回调也必须按最新规则关闭，不能改投宿主地址。
            Queue();
            var pending = store.Rows<Notification>().Single(n => n.Channel == "WEBHOOK" && n.DeliveryState == "PENDING");
            var reset = await client.Call(path + "/reset", method: "POST");
            CheckOverride(reset, false);
            NoWebhook(reset);
            Assert.Empty(store.Rows<NotificationRule>().ToList());
            await dispatcher.Dispatch(store, default);
            Assert.Equal("CLOSED", store.Get<Notification>(pending.Id).DeliveryState);
            await client.Call(path + "/test", method: "POST");
            Assert.Equal(count + 2, hook.Sent);
            Assert.Equal(hostRule.EncryptedWebhook, NotificationRuleService.Get(db.Main, kind)!.EncryptedWebhook);
            Assert.True(JsonNode.DeepEquals(saved, await Rule(system, kind)));
        }
    }

    [Fact]
    public void NotificationWindowsResetAtLocalMidnight()
    {
        var row = new Notification { ReminderDate = 20261216, ReminderCount = 3 };
        var rule = new NotificationRule { WorkdayStartHour = 9, WorkdayEndHour = 18, TimeZoneId = "Asia/Shanghai" };
        var start = new DateTimeOffset(2026, 12, 16, 1, 0, 0, TimeSpan.Zero);
        Assert.Equal((false, 20261216, 3), NotificationPolicy.Window(rule, start, row));
        Assert.Equal((true, 20261216, 3), NotificationPolicy.Window(rule, start.AddHours(9), row));
        Assert.Equal((true, 20261217, 0), NotificationPolicy.Window(rule, start.AddHours(15), row));
    }
}
