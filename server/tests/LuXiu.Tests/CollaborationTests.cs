using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private static int Number(JsonNode node, string key) => node[key]!.GetValue<int>();
    private static object Revision(JsonNode row) => new { version = Number(row, "version"), contentVersion = Number(row, "contentVersion") };
    private async Task<int> Pending() => Number(await Call("workbench/pending-summary"), "total");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NoticeLifecycle(int type)
    {
        await Login();
        string tenantId = Id(await CreateTenant(type, host.Password));
        await Switch(tenantId);
        await ConfigureInbox("NOTICE_APPROVAL");
        await ConfigureInbox("NOTICE_PUBLISH");
        await ConfigureInbox("NOTICE_RECEIPT");
        var role = await Call("roles", new { sortNo = 0, status = 1, code = "review", name = "Review",
            dataScope = 1, permissionCodes = new[] { "notice.view", "notice.approve" } }, 201);
        async Task<JsonNode> AddUser(string account, bool review) => await Call("users", new
        {
            status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = account, initialPassword = host.Password, roleIds = review ? new[] { Id(role) } : Array.Empty<string>()
        }, 201);
        await AddUser("first", true);
        await AddUser("second", true);
        var uid = Id(await AddUser("staff", false));
        async Task Use(string account) => Token(await Call("auth/login", new { account, password = host.Password, tenantId }));
        await Use("owner");
        var owner = api.DefaultRequestHeaders.Authorization;
        Assert.Equal(4, (await Call("notices/audience-options"))["users"]!.AsArray().Count);
        var shortcuts = await Call("workbench/shortcuts", new { menuCodes = new[] { "messages", "t.notice", "messages" } }, method: "PUT");
        Assert.Equal(2, shortcuts.AsArray().Count);
        await Call("workbench/shortcuts", new { menuCodes = new[] { "tenants" } }, 400, "PUT");
        var summary = await Call("workbench/summary");
        Assert.Null(summary["tenantExpiry"]);
        Assert.Equal("messages", summary["shortcuts"]![0]!["code"]!.ToString());
        await OverridePolicy("notice.receipt_mode", "MANUAL");
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        object Draft(string title, int? version = null) => new { noticeType = "ADMIN", priority = "NORMAL", title, content = "<b>News</b><script>bad</script>",
            audienceType = "USER",
            audienceIds = new[] { uid, uid }, version };
        var draft = await Call("notices", Draft("First"), 201);
        Assert.Equal("<b>News</b>", draft["content"]!.ToString());
        Assert.Single(draft["audienceIds"]!.AsArray());
        var path = "notices/" + Id(draft);
        async Task CheckTargets(string kind, string expected)
        {
            var messages = (await Call("notifications?businessType=" + kind + "&unreadOnly=true"))["items"]!.AsArray();
            var pending = (await Call("workbench/summary"))["todos"]!;
            var todos = pending["items"]!.AsArray();
            var group = Assert.Single(pending["groups"]!.AsArray(), n => n!["businessType"]!.ToString() == kind);
            Assert.Equal(kind == "NOTICE_RECEIPT" ? "/messages?category=NOTICE" : "/notices", group!["targetPath"]!.ToString());
            foreach (var items in new[] { messages, todos })
            {
                var item = Assert.Single(items, n => n!["businessType"]!.ToString() == kind && n["businessId"]!.ToString() == Id(draft));
                Assert.Equal(expected, item!["targetPath"]!.ToString());
            }
        }
        await Call(path + "/publish", Revision(draft), 409);
        await Use("staff");
        await Call(path, status: 404);
        await Call("notices/audience-options", status: 403);
        await Call(path + "/approve", Revision(draft), 403);
        var employee = api.DefaultRequestHeaders.Authorization;
        await Use("first");
        var first = api.DefaultRequestHeaders.Authorization;
        await CheckTargets("NOTICE_APPROVAL", "/notices?detail=" + Id(draft));
        Assert.Equal(1, await Pending());
        var msg = (await Call("notifications?unreadOnly=true"))["items"]![0]!;
        await Call("notifications/" + Id(msg) + "/read", method: "POST");
        Assert.Equal(0, Number(await Call("notifications/unread-count"), "unreadCount"));
        Assert.False((await Call("notifications?deliveryState=READ"))["items"]![0]!["businessClosed"]!.GetValue<bool>());
        Assert.Equal(1, await Pending());
        await Use("second");
        await Call("notifications/" + Id(msg) + "/read", status: 404, method: "POST");
        await Call("notifications/read-all", method: "POST");
        Assert.Equal(1, await Pending());
        using var other = host.CreateClient();
        other.BaseAddress = api.BaseAddress;
        other.DefaultRequestHeaders.Authorization = first;
        var race = await Task.WhenAll(api.PostAsJsonAsync(path + "/approve", Revision(draft)),
            other.PostAsJsonAsync(path + "/approve", Revision(draft)));
        Assert.Equal(new[] { 200, 409 }, race.Select(r => (int)r.StatusCode).Order());
        Assert.Equal(0, await Pending());
        Assert.Equal(1, Number(await Call("notifications?deliveryState=CLOSED"), "total"));
        api.DefaultRequestHeaders.Authorization = owner;
        var approved = await Call(path);
        Assert.Equal("APPROVED", approved["status"]!.ToString());
        await CheckTargets("NOTICE_PUBLISH", "/notices?detail=" + Id(draft));
        var edited = await Call(path, Draft("Revised", Number(approved, "version")), method: "PUT");
        Assert.Equal("DRAFT", edited["status"]!.ToString());
        Assert.Null(edited["approvedBy"]);
        Assert.Equal(2, Number(edited, "contentVersion"));
        await Call(path + "/approve", new { version = 2, contentVersion = 1 }, 409);
        await Call(path + "/publish", Revision(approved), 409);
        api.DefaultRequestHeaders.Authorization = first;
        Assert.Equal(1, await Pending());
        approved = await Call(path + "/approve", Revision(edited));
        api.DefaultRequestHeaders.Authorization = owner;
        Assert.Equal(1, await Pending());
        var published = await Call(path + "/publish", Revision(approved));
        Assert.Equal(1, Number(published, "expectedReceiptCount"));
        Assert.Equal(0, await Pending());
        Assert.Equal(0, Number(await Call("notices/mine"), "total"));
        api.DefaultRequestHeaders.Authorization = employee;
        Assert.Equal(1, Number(await Call("notices/mine"), "total"));
        Assert.Equal(1, Number((await Call("workbench/summary"))["todos"]!, "total"));
        await CheckTargets("NOTICE_RECEIPT", "/notices/mine?detail=" + Id(draft));
        await Call("notifications/read-all", method: "POST");
        Assert.Equal(1, await Pending());
        var receipt = await Call(path + "/confirm-receipt", method: "POST");
        Assert.Equal(1, Number(receipt, "confirmedCount"));
        Assert.Equal(receipt["confirmedAt"]!.ToString(), (await Call(path + "/confirm-receipt", method: "POST"))["confirmedAt"]!.ToString());
        Assert.Equal(0, await Pending());
        await Call(path + "/receipts", status: 403);
        api.DefaultRequestHeaders.Authorization = owner;
        var receipts = await Call(path + "/receipts");
        Assert.Equal(1, Number(receipts, "confirmedCount"));
        Assert.Equal(uid, receipts["items"]![0]!["userId"]!.ToString());
        await Call(path + "/withdraw", Revision(published));
        api.DefaultRequestHeaders.Authorization = employee;
        await Call(path, status: 404);
        Assert.Equal(0, Number(await Call("notices/mine"), "total"));
        await Login();
        await Switch(Id(await CreateTenant()));
        await Call(path, status: 404);
        await Call(path + "/receipts", status: 404);
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Hidden", content = "x", audienceType = "USER", audienceIds = new[] { uid } }, 400);
    }
    [Fact]
    public async Task DynamicAudienceAndOpenReceiptWithdrawal()
    {
        await Login();
        var tenantId = Id(await CreateTenant(1, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        await ConfigureInbox("NOTICE_RECEIPT");
        var owner = api.DefaultRequestHeaders.Authorization;
        var org = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "A", name = "Ops" }, 201));
        var role = Id(await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "writers", name = "Writers", permissionCodes = new[] { "notice.create" } }, 201));
        var user = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "writer", realName = "Writer", roleIds = new[] { role },
            orgId = org, initialPassword = host.Password }, 201));
        async Task<JsonNode> Publish(string kind, string[] ids, string receiptMode)
        {
            await OverridePolicy("notice.receipt_mode", receiptMode);
            var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = kind, content = "Announcement", audienceType = kind,
                audienceIds = ids }, 201);
            var row = await Call("notices/" + Id(draft) + "/publish", Revision(draft));
            Assert.Null(row["expectedReceiptCount"]);
            return row;
        }
        var dept = await Publish("ORG", [org], "MANUAL");
        var group = await Publish("ROLE", [role], "MANUAL");
        await Publish("ALL", [], "NONE");
        Token(await Call("auth/login", new { tenantId, account = "writer", password = host.Password }));
        var writer = api.DefaultRequestHeaders.Authorization;
        var options = await Call("notices/audience-options");
        Assert.Equal(2, options["orgs"]!.AsArray().Count);
        Assert.Null(options["users"]![0]!["phone"]);
        await Call("users", status: 403);
        Assert.Equal(3, Number(await Call("notices/mine"), "total"));
        Assert.Equal(2, await Pending());
        api.DefaultRequestHeaders.Authorization = owner;
        await Call($"users/{user}/roles", new { roleIds = Array.Empty<string>() }, method: "PUT");
        api.DefaultRequestHeaders.Authorization = writer;
        Assert.Equal(1, await Pending());
        await Call("notices/" + Id(group), status: 404);
        await Call("notices/" + Id(group) + "/confirm-receipt", status: 404, method: "POST");
        api.DefaultRequestHeaders.Authorization = owner;
        await Call("notices/" + Id(dept) + "/withdraw", Revision(dept));
        api.DefaultRequestHeaders.Authorization = writer;
        Assert.Equal(0, await Pending());
        Assert.Equal(1, Number(await Call("notices/mine"), "total"));
        var closed = await Call("notifications?businessType=NOTICE_RECEIPT&deliveryState=CLOSED");
        Assert.Equal(Id(dept), closed["items"]![0]!["businessId"]!.ToString());
        Assert.True(closed["items"]![0]!["businessClosed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task DeliveryStatesAndIsolation()
    {
        await Login();
        var tenantId = Id(await CreateTenant(2, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenant = db.Main.Get<Tenant>(long.Parse(tenantId));
        var store = db.For(tenant);
        foreach (var state in new[] { "PENDING", "SENT", "ATTENTION", "CLOSED", "READ" })
            store.Add(new Notification { RecipientId = tenant.AdminUserId, BusinessType = "SYSTEM_ALERT",
                Title = "Service", DeliveryState = state, BusinessClosed = state == "CLOSED",
                ReadAt = state == "READ" ? DateTime.UtcNow : null, TargetPath = "/messages" });
        foreach (var kind in new[] { "NOTICE_APPROVAL", "NOTICE_PUBLISH", "NOTICE_RECEIPT", "TENANT_EXPIRY", "SYSTEM_ALERT" })
            Assert.Equal(kind == "SYSTEM_ALERT" ? 5 : 0, Number(await Call("notifications?businessType=" + kind), "total"));
        foreach (var category in new[] { "NOTICE", "APPROVAL", "SECURITY", "SYSTEM" })
        {
            await Call("notifications?businessType=" + category, status: 400);
            Assert.Equal(category == "SECURITY" ? 5 : 0, Number(await Call("notifications?category=" + category), "total"));
        }
        Assert.Equal(0, Number(await Call("notifications/read-all", new { category = "SYSTEM" }), "updatedCount"));
        Assert.Equal(3, Number(await Call("notifications/unread-count"), "unreadCount"));
        Assert.Equal(3, Number(await Call("notifications/read-all", method: "POST"), "updatedCount"));
        Assert.Equal(0, Number(await Call("notifications/read-all", method: "POST"), "updatedCount"));
        Assert.Equal(4, Number(await Call("notifications?deliveryState=READ"), "total"));
        Assert.Equal(1, Number(await Call("notifications?deliveryState=CLOSED"), "total"));
        Assert.Equal(4, (await Call("workbench/summary"))["alerts"]!.AsArray().Count);
        Assert.Equal(0, await Pending());
    }
}
