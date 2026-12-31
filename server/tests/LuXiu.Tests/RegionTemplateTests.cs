using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task EmailPreviewsEncodeOnceAndRenderOnlyLineBreaks(string language)
    {
        await NewOwner();
        const string path = "notification-templates";
        var templates = (await Call($"{path}?channel=EMAIL&language={language}")).AsArray();
        Assert.Equal(5, templates.Count);
        const string value = "A & B <img src=x onerror=bad()> {{account}}";
        var parser = new AngleSharp.Html.Parser.HtmlParser();
        foreach (var row in templates)
        {
            var businessType = row!["businessType"]!.ToString();
            var input = new { businessType, channel = "EMAIL", language, titleTemplate = "{{title}}",
                bodyTemplate = "R&D\r\n{{title}}\n{{targetUrl}}", variables = new { title = value, targetUrl = "/?a=1&b=2" } };
            var preview = await Call(path + "/preview", input);
            Assert.Equal(value, preview["title"]!.ToString());
            var body = preview["body"]!.ToString();
            Assert.Equal("R&amp;D<br>A &amp; B &lt;img src=x onerror=bad()&gt; {{account}}<br>/?a=1&amp;b=2", body);
            using var document = parser.ParseDocument(body);
            var element = document.Body!;
            Assert.Equal(2, element.Children.Length);
            Assert.All(element.Children, child => Assert.Equal("br", child.LocalName));
            Assert.Equal("R&D" + value + "/?a=1&b=2", element.TextContent);
        }
        var inbox = await Call(path + "/preview", new { businessType = "SYSTEM_ALERT", channel = "INBOX", language,
            titleTemplate = "{{account}}", bodyTemplate = "R&D\n{{account}}", variables = new { account = value } });
        Assert.Equal("R&D\n" + value, inbox["body"]!.ToString());
    }

    [Fact]
    public async Task EmptyRegionDirectoryIsReadOnly()
    {
        await Login();
        const string path = "regions";
        Assert.Contains(Flatten(await Call("menus/my")), m => m["routePath"]!.ToString() == "/regions");
        Assert.Empty((await Call(path)).AsArray());
        Assert.Empty((await Call(path + "?parentId=0&enabledOnly=true")).AsArray());
        Assert.Empty((await Call(path + "?keyword=南山&level=3&status=1")).AsArray());
        const string item = path + "/1";
        await Call(item, status: 404);
        foreach (var (method, target) in new[] { (HttpMethod.Post, path), (HttpMethod.Put, item), (HttpMethod.Delete, item) })
        {
            using var request = new HttpRequestMessage(method, target);
            using var response = await api.SendAsync(request);
            Assert.Equal(System.Net.HttpStatusCode.MethodNotAllowed, response.StatusCode);
        }
    }

    [Fact]
    public async Task TemplateOverridesAreVersionedAndIsolated()
    {
        await Login();
        const string path = "notification-templates";
        const string query = path + "?businessType=NOTICE_APPROVAL&channel=EMAIL&language=en-US";
        var all = (await Call(path)).AsArray();
        Assert.Equal(20, all.Count);
        Assert.All(all, item =>
        {
            Assert.False(item!["customized"]!.GetValue<bool>());
            Assert.NotEmpty(item["variables"]!.AsArray());
            Assert.Equal(item["defaultBodyTemplate"]!.ToString(), item["bodyTemplate"]!.ToString());
        });
        var a = Id(await CreateTenant());
        var b = Id(await CreateTenant(2));
        await Switch(a);
        var input = new { enabled = true, businessType = "NOTICE_APPROVAL", channel = "EMAIL", language = "en-US",
            titleTemplate = "Review {{title}}", bodyTemplate = "For {{account}}: {{title}}", version = 0 };
        var saved = await Call(path, input, method: "PUT");
        Assert.True(saved["customized"]!.GetValue<bool>());
        Assert.Equal(1, Number(saved, "version"));
        await Call(path, input, 409, "PUT");
        var preview = await Call(path + "/preview", new { input.businessType, input.channel, input.language,
            input.titleTemplate, input.bodyTemplate, variables = new { account = "Ada", title = "<script>{{account}}</script>" } });
        Assert.Equal("For Ada: &lt;script&gt;{{account}}&lt;/script&gt;", preview["body"]!.ToString());
        await Call(path, new { enabled = true, input.businessType, input.channel, input.language, input.titleTemplate,
            bodyTemplate = "{{unknown}}", version = 1 }, 400, "PUT");
        await Switch(b);
        Assert.False((await Call(query))[0]!["customized"]!.GetValue<bool>());
        await Switch(a);
        Assert.Equal(input.bodyTemplate, (await Call(query))[0]!["bodyTemplate"]!.ToString());
        await Call(query, status: 405, method: "DELETE");
        var reader = await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "reader", name = "Reader", permissionCodes = new[] { "settings.view" } }, 201);
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "reader", realName = "Reader", initialPassword = host.Password,
            roleIds = new[] { Id(reader) } }, 201);
        Token(await Call("auth/login", new { account = "reader", tenantId = a, password = host.Password }));
        await Call(query);
        await Call(path + "/preview", input);
        await Call(path, input, 403, "PUT");
        await Call(query, status: 405, method: "DELETE");
    }

    [Fact]
    public async Task TemplatesRenderForRecipientAndReachCapturedMail()
    {
        var tenant = await NewOwner(2);
        var tid = Id(tenant);
        const string path = "notification-templates";
        const string kind = "NOTICE_APPROVAL";
        await Call("account/language", new { code = "en-US" }, method: "PUT");
        await Call("notification-rules/" + kind, new { enabled = true, inboxEnabled = true, webhookEnabled = false, workdayStartHour = 0, workdayEndHour = 24, timeZoneId = "Asia/Shanghai", reminderEnabled = false, reminderIntervalMinutes = 60, dailyReminderLimit = 3, emailEnabled = true, version = 0 }, method: "PUT");
        foreach (var channel in new[] { "INBOX", "EMAIL" })
            await Call(path, new { enabled = true, businessType = kind, channel, language = "en-US",
                titleTemplate = channel + " {{title}}", bodyTemplate = "{{account}}: {{title}}" }, method: "PUT");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(tid)));
        var owner = store.Rows<User>().First(u => u.Account == "owner");
        owner.Email = "owner@example.invalid";
        store.Save(owner, owner.Version);
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Q1 & Q2", content = "Agenda" }, 201);
        var inbox = Assert.Single((await Call("notifications"))["items"]!.AsArray())!;
        Assert.Equal("INBOX Q1 & Q2", inbox["title"]!.ToString());
        Assert.Equal("owner: Q1 & Q2", inbox["summary"]!.ToString());
        var delivery = store.Rows<Notification>().Single(n => n.Channel == "EMAIL");
        Assert.Equal("EMAIL Q1 & Q2", delivery.Title);
        Assert.Equal("owner: Q1 &amp; Q2", delivery.Summary);
        var dispatcher = ActivatorUtilities.CreateInstance<NotificationDeliveryJob>(scope.ServiceProvider,
            new TestClock { Offset = TimeSpan.FromMinutes(1) });
        await dispatcher.Dispatch(store, default);
        Assert.Equal("SENT", store.Get<Notification>(delivery.Id).DeliveryState);
        var files = Directory.GetFiles(Path.Combine(host.Root, "mail", tid), "*.eml");
        Assert.Contains(files, file =>
        {
            using var mail = MimeKit.MimeMessage.Load(file);
            return mail.Subject == "EMAIL Q1 & Q2" && mail.HtmlBody?.TrimEnd() == "owner: Q1 &amp; Q2";
        });
        await Call(path, new { businessType = kind, channel = "INBOX", language = "en-US", enabled = false,
            titleTemplate = "Ignored", bodyTemplate = "Ignored", version = 1 }, method: "PUT");
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Q3", content = "Agenda" }, 201);
        Assert.Contains((await Call("notifications"))["items"]!.AsArray(), n => n!["title"]!.ToString() == "Approval required · Q3");
    }
}
