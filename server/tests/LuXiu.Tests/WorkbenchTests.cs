using System.Text.Json.Nodes;
using LuXiu.Core;
using LuXiu.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task ExpiryCalendarAndRenewalStayAligned()
    {
        await Login();
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date;
        var tenants = new Dictionary<int, string>();
        foreach (var day in new[] { -1, 0, 7, 8, 30, 31, 2 })
        {
            var t = await CreateTenant();
            var id = Id(t);
            tenants.Add(day, id);
            var expireTime = new DateTimeOffset(today.AddDays(day).AddHours(day == 0 ? 0 : 23), TimeSpan.FromHours(8));
            var row = await Call($"tenants/{id}/expire-time", new { expireTime, version = 0 }, method: "PUT");
            Assert.Equal(day, Number(row, "remainingDays"));
            if (day == 2) await Call($"tenants/{id}/status", new { version = 1, status = 2 }, method: "PUT");
        }
        async Task Check(string bucket, string field, int[] expected)
        {
            var summary = (await Call("workbench/summary"))["tenantExpiry"]!;
            var page = await Call("tenants?expiryBucket=" + bucket + "&pageSize=100");
            Assert.Equal("Asia/Shanghai", summary["timeZone"]!.ToString());
            Assert.Equal(Number(summary, field), Number(page, "total"));
            var ids = page["items"]!.AsArray().Select(n => Id(n!)).ToArray();
            Assert.Equal(ids.Length, ids.Distinct().Count());
            Assert.Equal(expected.Select(d => tenants[d]).Order(), ids.Where(tenants.ContainsValue).Order());
            foreach (var day in expected)
                Assert.Equal(day, Number(await Call("tenants/" + tenants[day]), "remainingDays"));
        }
        await Check("EXPIRED", "expiredCount", [-1]);
        await Check("EXPIRING_7D", "expiring7DaysCount", [0, 7]);
        await Check("EXPIRING_30D", "expiring30DaysCount", [0, 7, 8, 30]);
        await Check("UPDATED_TODAY", "updatedTodayCount", [-1, 0, 7, 8, 30, 31, 2]);
        var renew = new { version = 1, expireTime = DateTimeOffset.UtcNow.AddDays(60) };
        var path = "tenants/" + tenants[7] + "/expire-time";
        await Call(path, renew, method: "PUT");
        await Call(path, renew, 409, "PUT");
        await Check("EXPIRING_7D", "expiring7DaysCount", [0]);
        var updated = (await Call("tenants?expiryBucket=UPDATED_TODAY&pageSize=100"))["items"]!.AsArray();
        Assert.Single(updated, x => Id(x!) == tenants[7]);
        await Call("tenants?expiryBucket=invalid", status: 400);
    }

    private sealed class Future(DateTimeOffset time) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => time;
    }

    [Fact]
    public async Task ScheduledAndMissedPublication()
    {
        await Login();
        var tenantId = Id(await CreateTenant(2, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        await ConfigureInbox("NOTICE_PUBLISH");
        await ConfigureInbox("NOTICE_RECEIPT");
        var row = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Policy", content = "Content" }, 201);
        var path = "notices/" + Id(row);
        var when = DateTimeOffset.UtcNow.AddHours(1);
        async Task<JsonNode> Schedule(JsonNode item) => await Call(path + "/schedule",
            new { version = Number(item, "version"), contentVersion = 1, scheduledAt = when });
        void Poll(DateTimeOffset now)
        {
            using var scope = host.Services.CreateScope();
            var sp = scope.ServiceProvider;
            new NoticeScheduler(sp.GetRequiredService<Database>(), new Future(now), sp.GetRequiredService<ILogger<NoticeScheduler>>(),
                sp.GetRequiredService<IEventPublisher>(), sp.GetRequiredService<Inbox>(),
                sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(), sp.GetRequiredService<PlatformSettings>()).Run();
        }
        row = await Schedule(row);
        Assert.Equal("SCHEDULED", row["status"]!.ToString());
        Assert.Equal(0, await Pending());
        row = await Call(path + "/cancel-schedule", Revision(row));
        Assert.Equal("DRAFT", row["status"]!.ToString());
        await Schedule(row);
        await OverridePolicy("notice.missed_schedule", "RECONFIRM");
        Poll(when.AddHours(1));
        row = await Call(path);
        Assert.Equal("RECONFIRM", row["status"]!.ToString());
        Assert.Equal(1, Number(await Call("notifications?deliveryState=ATTENTION"), "total"));
        Assert.Equal(1, await Pending());
        await Schedule(row);
        Poll(when.AddSeconds(10));
        Poll(when.AddSeconds(20));
        row = (await Call("notices/mine"))["items"]![0]!;
        Assert.Equal("PUBLISHED", row["status"]!.ToString());
        Assert.Null(row["expectedReceiptCount"]);
        Assert.False(row["confirmed"]!.GetValue<bool>());
        var reminder = Assert.Single((await Call("notifications?businessType=NOTICE_RECEIPT"))["items"]!.AsArray());
        Assert.Equal("/notices/mine?detail=" + Id(row), reminder!["targetPath"]!.ToString());
        var result = await Task.WhenAll(Call(path), Call(path));
        Assert.Equal(result[0]["confirmedAt"]!.ToString(), result[1]["confirmedAt"]!.ToString());
        Assert.Equal(1, Number(await Call(path + "/receipts"), "total"));
        Assert.Equal(0, await Pending());
        await Call(path + "/confirm-receipt", status: 409, method: "POST");
    }

    [Fact]
    public async Task TasksUseCurrentPermissionsNotDisplayLimit()
    {
        await Login();
        var tenantId = Id(await CreateTenant(1, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        await ConfigureInbox("NOTICE_APPROVAL");
        JsonNode? last = null;
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        for (int i = 0; i < 10; i++)
            last = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = $"Bulletin {i}", content = "A" }, 201);
        var todos = (await Call("workbench/summary"))["todos"]!;
        Assert.Equal(10, Number(todos, "total"));
        Assert.Equal(8, todos["items"]!.AsArray().Count);
        Assert.Equal(10, await Pending());
        await Call("notices/" + Id(last!), method: "DELETE");
        Assert.Equal(9, await Pending());
        Assert.Equal(9, Number(await Call("notifications/unread-count"), "unreadCount"));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "review", name = "Review",
            dataScope = 1, permissionCodes = new[] { "notice.view", "notice.approve" } }, 201));
        var account = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "reviewer", realName = "Review", initialPassword = host.Password,
            roleIds = new[] { role } }, 201));
        var owner = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId, account = "reviewer", password = host.Password }));
        var reviewer = api.DefaultRequestHeaders.Authorization;
        Assert.Equal(9, await Pending());
        api.DefaultRequestHeaders.Authorization = owner;
        await Call("users/" + account + "/roles", new { roleIds = Array.Empty<string>() }, method: "PUT");
        api.DefaultRequestHeaders.Authorization = reviewer;
        Assert.Equal(0, await Pending());
    }

    [Theory]
    [InlineData("zh-CN", "预约时间必须晚于当前时间。")]
    [InlineData("en-US", "Choose a future publication time.")]
    public async Task NoticeErrorLanguage(string language, string message)
    {
        await Login();
        await Switch(Id(await CreateTenant()));
        Language(language);
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Hello", content = "x" }, 201);
        var error = await Call("notices/" + Id(draft) + "/schedule", new { version = 0, contentVersion = 1,
            scheduledAt = DateTimeOffset.UtcNow.AddDays(-1) }, 400);
        Assert.Equal(message, error["message"]!.ToString());
        Assert.Equal("NOTICE_SCHEDULE_INVALID", error["code"]!.ToString());
    }

    [Fact]
    public void NotificationPathsAreClosed()
    {
        foreach (var category in new[] { "NOTICE", "APPROVAL", "TENANT_EXPIRY", "SECURITY", "SYSTEM" })
            Assert.Equal("/messages?category=" + category, DeliveryRules.Target("/messages?category=" + category));
        foreach (var category in new[] { "", "notice", "UNKNOWN", "NOTICE&next=/", "SYSTEM#x", "NOTICE\n" })
            Assert.False(DeliveryRules.Safe("/messages?category=" + category));
        foreach (var prefix in new[] { "/notices?detail=", "/notices/mine?detail=" })
        {
            foreach (var id in new[] { "123", "9223372036854775807" })
            {
                Assert.True(DeliveryRules.Safe(prefix + id));
                Assert.Equal(prefix + id, DeliveryRules.Target(prefix + id));
            }
            foreach (var id in new[] { "", "0", "01", "-1", "+1", "１２", "9223372036854775808", "1&next=/", "1#x", "1\n" })
            {
                Assert.False(DeliveryRules.Safe(prefix + id));
                Assert.Equal("/messages", DeliveryRules.Target(prefix + id));
            }
        }
        foreach (var value in new[] { "/home", "/tenants", "/tenants?expiryBucket=EXPIRED", "/notices", "/notices/mine", "/notices/107", "/messages" })
            Assert.True(DeliveryRules.Safe(value));
        foreach (var value in new[] { "//site", "https://site", "/notices/1#fragment", "/notices/0", "/tenants?expiryBucket=EXPIRED&next=/", "/messages\n" })
            Assert.False(DeliveryRules.Safe(value));
        // 旧收件箱链接保留阅读视角，已存储的单端历史详情路径仍原样返回。
        foreach (var (oldPath, target) in new[] { ("/t/inbox/notices/12", "/notices/mine?detail=12"),
            ("/notices/107", "/notices/107"), ("/t/notices/7", "/notices/7"),
            ("/t/users/29", "/users?detail=29"), ("/p/tenants/15", "/tenants?detail=15"), ("/t/home", "/home"),
            ("/p/tenants/15?next=/", "/messages"), ("/t/users/9999999999999999999", "/messages") })
        {
            Assert.Equal(target, DeliveryRules.Target(oldPath));
            Assert.True(DeliveryRules.Safe(target));
        }
    }
}
