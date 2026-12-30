using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private async Task ConfigureInbox(string kind, bool email = false) =>
        await Call("notification-rules/" + kind, new { enabled = true, inboxEnabled = true, emailEnabled = email,
            webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "UTC",
            reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3 }, method: "PUT");

    private sealed class DeliveryStub(string channel, bool success) : INotificationChannelSender
    {
        public int Sent { get; private set; }
        public string? LastTitle { get; private set; }
        public string Channel => channel;
        public Task<bool> SendAsync(NotificationRule rule, User user, string title, string path, CancellationToken cancellation, string? body = null)
        {
            Assert.Equal(rule.TenantId, user.TenantId);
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

        await probe.ConfigureInbox("NOTICE_APPROVAL");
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
        Assert.Equal(5, defaults.Count);
        var required = new Dictionary<string, object> {
            ["enabled"] = true, ["inboxEnabled"] = true, ["emailEnabled"] = false, ["webhookEnabled"] = false,
            ["workdayStartHour"] = 0, ["workdayEndHour"] = 24, ["timeZoneId"] = "UTC",
            ["reminderEnabled"] = false, ["reminderIntervalMinutes"] = 60, ["dailyReminderLimit"] = 3
        };
        foreach (var field in required.Keys)
        {
            Assert.All(defaults, x => Assert.NotNull(x![field]));
            var incomplete = new Dictionary<string, object>(required);
            incomplete.Remove(field);
            await Call(path, incomplete, 400, "PUT");
        }
        await Call(path + "/test", status: 200, method: "POST");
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
                        migrations = store.Rows<SchemaMigration>().Select(x => x.Version).ToList(),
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
        await Call(path, new { enabled = true, inboxEnabled = true, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", webhookUrl = "******", webhookEnabled = true, emailEnabled = true,
            reminderEnabled = true, reminderIntervalMinutes = 30, dailyReminderLimit = 1,
            version = Number(saved, "version") }, method: "PUT");
        Assert.Equal(cipher, store.Rows<NotificationRule>().ToList().Single(r => !string.IsNullOrEmpty(r.EncryptedWebhook)).EncryptedWebhook);
        var probe = (await Call(path + "/test", method: "POST"))["results"]!.AsArray();
        Assert.Equal(new[] { "SENT", "ATTENTION", "ATTENTION" }, probe.Select(r => r!["status"]!.ToString()));
        var email = new DeliveryStub("EMAIL", true);
        var hook = new DeliveryStub("WEBHOOK", false);
        var clock = new TestClock { Offset = TimeSpan.FromMinutes(1) };
        var router = new ChannelRouter([new InboxChannelSender(), email, hook],
            sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        var dispatcher = ActivatorUtilities.CreateInstance<NotificationDispatcher>(sp, clock, router);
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
        required["webhookUrl"] = isolation == 1 ? "" : null!;
        var cleared = await Call(path, required, method: "PUT");
        Assert.False(cleared["hasWebhookUrl"]!.GetValue<bool>());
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
