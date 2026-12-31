using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Microsoft.AspNetCore.Hosting;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TenantStartsWithCompanyAndAssignedOwner(int kind)
    {
        var tenant = await NewOwner(kind);
        var root = Assert.Single((await Call("orgs/tree")).AsArray())!;
        Assert.Equal("0", root["parentId"]!.ToString());
        Assert.Equal("201", root["orgType"]!.ToString());
        Assert.Equal(tenant["name"]!.ToString(), root["name"]!.ToString());
        Assert.Equal(tenant["code"]!.ToString(), root["code"]!.ToString());
        Assert.Equal(0, Number(root, "sortNo"));
        Assert.Equal(1, Number(root, "status"));
        Assert.Equal(Id(root), (await Call("auth/me"))["orgId"]!.ToString());
        var path = "orgs/" + Id(root);
        var other = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "OTHER", name = "Other" }, 201));
        Assert.Equal(ErrorCodes.OrgRootProtected, (await Call(path, status: 409, method: "DELETE"))["code"]!.ToString());
        Assert.Equal(ErrorCodes.OrgRootProtected, (await Call(path + "/merge", new { targetOrgId = other, version = 0 }, 409))["code"]!.ToString());
        await Call(path, new { parentId = 0L, status = 1, sortNo = 0, code = root["code"]!.ToString(), name = root["name"]!.ToString(), orgType = "101", version = 0 }, method: "PUT");
    }

    [Fact]
    public async Task OnlyGroupsRestrictParentType()
    {
        await NewOwner();
        async Task<string> Add(string code, string orgType, string parentId) =>
            Id(await Call("orgs", new { status = 1, sortNo = 0, code, name = code, orgType, parentId }, 201));
        var group = await Add("GROUP", "101", "0");
        var nested = await Add("NESTED", "101", group);
        await Add("LEAF", "101", nested);
        var parent = group;
        foreach (var type in new[] { "401", "201", "301", "501" })
        {
            parent = await Add("NODE" + type, type, parent);
            var error = await Call("orgs", new { status = 1, sortNo = 0, code = "BAD", name = "Bad", orgType = "101", parentId = parent }, 400);
            Assert.Equal(ErrorCodes.OrgTypeInvalid, error["code"]!.ToString());
        }
        var company = await Add("COMPANY", "201", parent);
        var downgrade = await Call("orgs/" + group, new { parentId = 0L, status = 1, sortNo = 0, code = "GROUP", name = "Group", orgType = "201", version = 0 }, 400, "PUT");
        Assert.Equal(ErrorCodes.OrgTypeInvalid, downgrade["code"]!.ToString());
        var move = await Call("orgs/" + nested, new { status = 1, sortNo = 0, code = "NESTED", name = "Nested", parentId = company, orgType = "101", version = 0 }, 400, "PUT");
        Assert.Equal(ErrorCodes.OrgTypeInvalid, move["code"]!.ToString());
        var merge = await Call("orgs/" + nested + "/merge", new { targetOrgId = company, version = 0 }, 400);
        Assert.Equal(ErrorCodes.OrgTypeInvalid, merge["code"]!.ToString());
        var preview = await Csv("orgs", "BAD,Group,PLAN,101,0,,1\r\nPLAN,Region,,401,0,,1\r\n");
        Assert.Equal(1, Number(preview["summary"]!, "errorCount"));
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task MenuExternalErrorsAreDistinctFromInternalRoutes(string language)
    {
        await Login();
        Language(language);
        var input = new MenuInput("external-test", false, "EXTERNAL", "External", ParentId: 0,
            SortNo: 0, Visible: true, Status: 1, Url: "https://example.org/guide", OpenMode: "NEW_WINDOW",
            KeepAlive: false, AffixTab: false);
        foreach (var invalid in new[]
        {
            input with { Url = "http://example.org/" },
            input with { Url = "https://user@example.org/" },
            input with { Url = "https://127.0.0.1/" },
            input with { Url = "https://[::1]/" },
            input with { Url = null },
            input with { Url = "https://example.org/" + new string('a', 200) },
            input with { OpenMode = "UNKNOWN" },
            input with { OpenMode = null }
        })
            await CheckError(await api.PostAsJsonAsync("menus", invalid), language, ErrorCodes.MenuExternalUrlInvalid);

        var route = input with { MenuType = "ROUTE", Url = null, OpenMode = null, RoutePath = "//example.org" };
        await CheckError(await api.PostAsJsonAsync("menus", route), language, ErrorCodes.MenuRouteInvalid);
        var saved = await Call("menus", input with { Code = "external-" + language }, 201);
        Assert.Equal(input.Url, saved["url"]!.ToString());
        saved["openMode"] = "UNKNOWN";
        await CheckError(await api.PutAsJsonAsync("menus/" + Id(saved), saved), language, ErrorCodes.MenuExternalUrlInvalid);
    }

    [Fact]
    public async Task WaveOneGlobalMenusAndTenantMembership()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.CheckWaveOneGlobalMenusAndTenantMembership();
    }

    private async Task CheckWaveOneGlobalMenusAndTenantMembership()
    {
        await Login();
        var tenant = Id(await CreateTenant(1, host.Password));
        await Switch(tenant);
        var owner = Id((await Call("users?keyword=owner"))["items"]!.AsArray().Single()!);
        var pages = Flatten(await Call("menus/my")).Select(x => x["routePath"]?.ToString()).ToArray();
        Assert.Contains("/users", pages);
        Assert.Contains("/roles", pages);
        await Call("menus");
        var suffix = Guid.NewGuid().ToString("N")[..9];
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "op" + suffix, name = "Operations", dataScope = 1,
            permissionCodes = new[] { "user.manage" } }, 201));
        var account = "op" + suffix;
        var uid = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = "Operator", initialPassword = host.Password }, 201));
        var members = "roles/" + role + "/users";
        Assert.Equal(1, Number(await Call(members, new { userIds = new[] { uid } }), "updatedCount"));
        await Call(members, new { userIds = new[] { owner } }, 403);
        var origin = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId = tenant, account, password = host.Password }));
        await Call("users");
        await Call("users/" + owner + "/avatar", status: 403, method: "DELETE");
        await Call("roles", status: 403);
        api.DefaultRequestHeaders.Authorization = origin;
        var menuId = Id(Flatten(await Call("menus/my")).Single(x => x["routePath"]?.ToString() == "/users"));
        var menu = await Call("menus/" + menuId);
        menu["title"] = "Directory";
        menu["visible"] = false;
        var hidden = await Call("menus/" + menuId, menu, method: "PUT");
        Assert.False(hidden["visible"]!.GetValue<bool>());
        Assert.Equal("Directory", hidden["title"]!.ToString());
        Assert.DoesNotContain(Flatten(await Call("menus/my")), x => Id(x) == menuId);
        hidden["visible"] = true;
        await Call("menus/" + menuId, hidden, method: "PUT");
        Assert.Contains(Flatten(await Call("menus/my")), x => Id(x) == menuId);
        var parentId = Id(await Call("menus", new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, superAdminOnly = false, code = "links", title = "Resources", menuType = "GROUP" }, 201));
        await Call("menus", new { visible = true, keepAlive = false, affixTab = false, sortNo = 0, status = 1, parentId, superAdminOnly = false, code = "kb", title = "Library", menuType = "EXTERNAL",
            url = "https://example.org/guide", openMode = "EMBED" }, 201);
        Assert.Contains(Flatten(await Call("menus/my")), n => n["code"]!.ToString() == "kb");
        await Call("menus/" + parentId, status: 409, method: "DELETE");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WaveOneScopePositionsAndMerge(int type)
    {
        await Login();
        var tenantId = Id(await CreateTenant(type, host.Password));
        await Switch(tenantId);
        var root = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "hq", name = "Head office" }, 201));
        await Call("orgs/" + root, status: 409, method: "DELETE");
        var from = Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code = "sales", name = "Sales", parentId = root,
            leaderName = "Lin", phone = "12345678901", email = "sales@example.org" }, 201));
        var to = Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code = "ops", name = "Operations", parentId = root }, 201));
        var child = Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code = "design", name = "Design", parentId = from }, 201));
        var posId = Id(await Call("positions", new { sortNo = 0, status = 1, code = "mgr", name = "Manager" }, 201));
        var secondary = Id(await Call("positions", new { sortNo = 0, status = 1, code = "eng", name = "Engineer" }, 201));
        var employee = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, account = "worker", realName = "Worker", orgId = from,
            posId, posIds = new[] { secondary } }, 201));
        Assert.Equal(2, (await Call("users/" + employee))["posIds"]!.AsArray().Count);
        await Call("positions/" + secondary, status: 409, method: "DELETE");
        var authorRole = Id(await Call("roles", new { sortNo = 0, status = 1, code = "writer", name = "Writer", dataScope = 1,
            permissionCodes = new[] { "file.manage", "notice.create", "notice.view" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "writer", realName = "Writer", orgId = from, initialPassword = host.Password, roleIds = new[] { authorRole } }, 201);
        var manager = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId, account = "writer", password = host.Password }));
        var file = Id(await UploadForm("files/upload", Encoding.UTF8.GetBytes("Schedule"), "agenda.txt", "bizType", "event", 201));
        var notice = Id(await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Schedule", content = "Briefing", audienceType = "ORG", audienceIds = new[] { from } }, 201));
        api.DefaultRequestHeaders.Authorization = manager;
        await OverridePolicy("org.merge_notice_audience", "MOVE");
        await Call("orgs/" + from + "/merge", new { targetOrgId = to, version = 0 });
        Assert.Equal(to, (await Call("files/" + file))["orgId"]!.ToString());
        var moved = await Call("notices/" + notice);
        Assert.Equal(to, moved["orgId"]!.ToString());
        Assert.Equal(to, moved["audienceIds"]![0]!.ToString());
        Assert.Equal(to, (await Call("orgs/" + child))["parentId"]!.ToString());
        Assert.Equal(to, (await Call("users/" + employee))["orgId"]!.ToString());
        await Call("orgs/" + from, status: 404);
        await Call("users/transfer", new { userIds = new[] { employee }, targetOrgId = child });
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "scoped", name = "Scoped", dataScope = 4,
            permissionCodes = new[] { "user.view", "user.manage", "notice.view", "notice.approve" },
            permissionScopes = new[] { new { permissionCode = "user.view", dataScope = 5, customOrgIds = new[] { child } } } }, 201));
        Assert.Single((await Call("roles/" + role))["permissionScopes"]!.AsArray());
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "delegate", realName = "Delegate", orgId = to, roleIds = new[] { role }, initialPassword = host.Password }, 201);
        Token(await Call("auth/login", new { account = "delegate", tenantId, password = host.Password }));
        Assert.Equal(1, Number(await Call("users"), "total"));
        await Call("users/" + employee, status: 404, method: "DELETE");
        await Call("menus", status: 403);
    }

    [Fact]
    public async Task WaveOnePackageAndExpiry()
    {
        await Login();
        var ids = Flatten(await Call("tenant-packages/grantable-menus")).Where(n => n["permissionCode"]?.ToString() == "user.view").Select(Id).ToArray();
        var code = "batch" + Guid.NewGuid().ToString("N")[..10];
        var packageId = Id(await Call("tenant-packages", new { status = 1, code, name = "Office", menuIds = ids }, 201));
        var tenant = Id(await Call("tenants", new { code, name = "Office", packageId, tenantType = 1, status = 1, adminRealName = "Owner", adminAccount = "owner",
            expireTime = DateTime.UtcNow.AddDays(3) }, 201));
        var path = "tenants/" + tenant;
        var grants = path + "/feature-grants";
        Assert.Equal(packageId, (await Call(grants))["packageId"]!.ToString());
        var impact = await Call(grants + "/preview", new { grantedMenuIds = Array.Empty<string>() });
        Assert.NotEmpty(impact["removedMenuIds"]!.AsArray());
        await Call("tenant-packages/" + packageId, new { status = 1, code, name = "Office", menuIds = Array.Empty<string>(), version = 0 }, method: "PUT");
        await Call("tenant-packages/" + packageId + "/sync", new { version = 0 }, 409);
        var sync = await Call("tenant-packages/" + packageId + "/sync", new { version = 1 });
        Assert.Equal(1, Number(sync, "updatedCount"));
        using var verification = host.Services.CreateScope();
        var main = verification.ServiceProvider.GetRequiredService<Database>().Main;
        var historyCount = main.Db.Ado.GetInt("select count(*) from sys_tenant_feature_grant_history where tenant_id = @id", new { id = long.Parse(tenant) });
        Assert.Equal(2, historyCount);
        var history = await Call(grants + "/history");
        Assert.Equal(2, Number(history, "total"));
        Assert.All(history["items"]!.AsArray(), entry => Assert.False(string.IsNullOrWhiteSpace(entry!["operatorName"]!.ToString())));
        await Call(grants, new { packageId, version = 1 }, 409, "PUT");
        await Call(path + "/expiry-plan", new { days = new[] { 7, 7, 1 }, channel = "IN_APP", systemChannel = "IN_APP", version = 0 }, method: "PUT");
        var task = (await Call("ops/tasks?keyword=tenant_expiry"))["items"]![0]!;
        await Call("ops/tasks/" + Id(task) + "/trigger", method: "POST");
        var recipient = long.Parse(tenant);
        // 套餐未授予设置权限，仍直接继承全局到期规则。重复执行不能重复入队。
        var target = verification.ServiceProvider.GetRequiredService<Database>().For(main.Get<Tenant>(recipient));
        Assert.Empty(target.Rows<LuXiu.Application.NotificationRule>().ToList());
        Assert.NotNull(main.Rows<ExpiryDelivery>().Single(d => d.RecipientTenantId == recipient).QueuedAt);
        for (var i = 0; i < 2; i++) await Call("ops/tasks/" + Id(task) + "/trigger", method: "POST");
        Assert.NotNull(main.Rows<ExpiryDelivery>().Single(d => d.RecipientTenantId == recipient).QueuedAt);
        var deliveries = await Call(path + "/expiry-deliveries");
        Assert.Equal(2, Number(deliveries, "total"));
        Assert.All(deliveries["items"]!.AsArray(), d => Assert.Equal("Office", d!["tenantName"]!.ToString()));
        var received = (await Call("expiry-reminders/deliveries?pageSize=100"))["items"]!.AsArray();
        Assert.Contains(received, d => d!["tenantId"]!.ToString() == tenant && d["tenantName"]!.ToString() == "Office");
        var reminders = (await Call("notifications?businessType=TENANT_EXPIRY&pageSize=100"))["items"]!.AsArray();
        Assert.Contains(reminders, n => n!["targetPath"]!.ToString() == "/tenants?detail=" + tenant);
        var session = api.DefaultRequestHeaders.Authorization;
        var resetUser = await Call(path + "/reset-admin-password", method: "POST");
        var temp = resetUser["temporaryPassword"]!.ToString();
        Token(await Call("auth/login", new { tenantId = tenant, account = "owner", password = temp }));
        Token(await Call("account/password", new { newPassword = host.Password }, method: "PUT"));
        var reminder = Assert.Single((await Call("notifications?businessType=TENANT_EXPIRY"))["items"]!.AsArray());
        Assert.Equal("/messages", reminder!["targetPath"]!.ToString());
        api.DefaultRequestHeaders.Authorization = session;
        var reset = await Call(path + "/reset-admin-password", method: "POST");
        Assert.NotEmpty(reset["temporaryPassword"]!.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ExpiryDeliveryNamesAreScopedToTheCurrentRecipient(int kind)
    {
        var tenant = await NewOwner(kind);
        var id = long.Parse(Id(tenant));
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        foreach (var (target, recipient) in new[] { (id, id), (id, Store.System), (Store.System, id) })
            main.Add(new ExpiryDelivery
            {
                TenantId = target, RecipientTenantId = recipient, EventKey = Guid.NewGuid().ToString("N"),
                Days = 3, Deadline = DateTime.UtcNow.AddDays(3), Channel = "IN_APP"
            });
        var page = await Call("expiry-reminders/deliveries");
        Assert.Equal(1, Number(page, "total"));
        var row = Assert.Single(page["items"]!.AsArray())!;
        Assert.Equal(Id(tenant), row["tenantId"]!.ToString());
        Assert.Equal(tenant["name"]!.ToString(), row["tenantName"]!.ToString());
        await Call($"tenants/{id}/expiry-deliveries", status: 403);
    }

    [Fact]
    public async Task WaveOneEmailConfirmationAndRecovery()
    {
        await Login();
        Assert.True((await Call("auth/forgot", new { tenantId = Store.System.ToString(), account = host.SuperAccount })).GetValue<bool>());
        var admin = api.DefaultRequestHeaders.Authorization;
        var tenant = await CreateTenant(1, host.Password);
        var tenantId = Id(tenant);
        Token(await Call("auth/login", new { account = "owner", tenantId, password = host.Password }));
        await OverridePolicy("auth.recovery_mode", "EMAIL");
        var account = "recoverable";
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = "Employee", initialPassword = host.Password }, 201);
        Token(await Call("auth/login", new { account, tenantId, password = host.Password }));
        var email = Guid.NewGuid().ToString("N") + "@example.org";
        string Link(string path)
        {
            var folder = Path.Combine(host.Root, "mail", tenantId);
            var body = Directory.GetFiles(folder, "*.eml").Select(f => MimeKit.MimeMessage.Load(f)).Single(m =>
                m.To.Mailboxes.Any(a => a.Address == email) && m.TextBody?.Contains(path) == true).TextBody!;
            return Regex.Match(body, @"token=([0-9]+\.[0-9A-F]+)").Groups[1].Value;
        }
        await Call("account/email", new { email }, method: "PUT");
        var confirm = new { token = Link("/confirm-email") };
        await Call("auth/confirm-email", confirm);
        await Call("auth/confirm-email", confirm, 400);
        Assert.True((await Call("account/profile"))["emailVerified"]!.GetValue<bool>());
        // 第二家企业同名账号不应触发任一家邮件。仅输入已验证邮箱时可定位到唯一归属。
        api.DefaultRequestHeaders.Authorization = admin;
        var second = await CreateTenant(2, host.Password);
        await Switch(Id(second));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0,
            posId = await CreatePosition(), account, realName = "Colleague", initialPassword = host.Password }, 201);
        api.DefaultRequestHeaders.Authorization = null;
        var signIn = await Call("auth/login", new { account = email.ToUpperInvariant(), password = host.Password });
        Assert.Equal(tenantId, signIn["user"]!["tenantId"]!.ToString());
        foreach (var value in new[] { host.SuperAccount, account, "missing@example.org" })
            Assert.True((await Call("auth/forgot", new { account = value })).GetValue<bool>());
        api.DefaultRequestHeaders.Host = second["host"]!.ToString();
        Assert.True((await Call("auth/forgot", new { account = email })).GetValue<bool>());
        api.DefaultRequestHeaders.Host = null;
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(long.Parse(tenantId));
        Assert.False(store.Rows<AccountChallenge>().Any(c => c.Purpose == "recover"));
        Assert.True((await Call("auth/forgot", new { account = "  " + email.ToUpperInvariant() + " " })).GetValue<bool>());
        Assert.True(store.Rows<AccountChallenge>().Any(c => c.Purpose == "recover"));
        Token(signIn);
        var password = Guid.NewGuid().ToString("N") + "a1!";
        var recover = new { token = Link("/recover"), newPassword = password };
        await Call("auth/recover", recover);
        await Call("auth/recover", recover, 400);
        await Call("auth/me", status: 401);
        Token(await Call("auth/login", new { account, tenantId, password }));
        await Call("auth/logout", new { mode = "ALL" });
        await Call("auth/me", status: 401);
    }

    [Fact]
    public async Task WaveOneImportReceiptAndExports()
    {
        await Login();
        foreach (var resource in new[] { "parameters", "tenant-packages" })
            (await api.PostAsJsonAsync("exports/" + resource, new { format = "xlsx" })).EnsureSuccessStatusCode();
        await Switch(Id(await CreateTenant()));
        await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "hq", name = "Head office" }, 201);
        Assert.True(Number(await Call("org-imports/limits"), "maxRows") > 0);
        using var data = new MultipartFormDataContent();
        data.Add(new StringContent("orgs"), "kind");
        data.Add(new StringContent("CREATE_ONLY"), "mode");
        data.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("code,name,parentCode,orgType,sortNo,remark,status\nhq,Changed,,301,0,,1\nsales,Sales,hq,301,0,,1\n")), "file", "orgs.csv");
        var response = await api.PostAsync("org-imports/preview", data);
        var doc = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.True(response.IsSuccessStatusCode, doc["code"]?.ToString());
        var preview = doc["data"]!;
        Assert.Equal(1, Number(preview["summary"]!, "errorCount"));
        var request = new { mode = "CREATE_ONLY", importToken = preview["importToken"]!.ToString(), skipErrors = true };
        var result = await Call("org-imports/commit", request);
        Assert.Equal(1, Number(result, "createdCount"));
        var errors = await api.PostAsJsonAsync("org-imports/errors?format=csv", request);
        Assert.Contains("hq", await errors.Content.ReadAsStringAsync());
        await Call("org-imports/commit", request, 409);
        var dictTypeId = Id((await Call("dict-types"))["items"]![0]!);
        foreach (var resource in new[] { "dict-items", "parameters" })
            (await api.PostAsJsonAsync("exports/" + resource, new { dictTypeId, format = "csv" })).EnsureSuccessStatusCode();
    }
    private sealed class ChallengeHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("challenges.cloudflare.com", request.RequestUri!.Host);
            var value = await request.Content!.ReadAsStringAsync(ct);
            return new() { Content = JsonContent.Create(new { success = value.Contains("response=approved") }) };
        }
    }

    [Fact]
    public async Task WaveOneExternalChallenge()
    {
        using var isolated = new Host();
        using var server = isolated.WithWebHostBuilder(b => b
            .ConfigureServices(services => services.AddHttpClient("challenge").ConfigurePrimaryHttpMessageHandler(() => new ChallengeHandler())));
        Host.SetParameter(server.Services, "captcha.site_key", "widget");
        Host.SetParameter(server.Services, "captcha.secret", Guid.NewGuid().ToString("N"));
        Host.SetParameter(server.Services, "captcha.mode", "TURNSTILE");
        Host.SetParameter(server.Services, "captcha.enabled", "1");
        using var client = server.CreateClient();
        var brand = await client.GetFromJsonAsync<JsonObject>("/api/v1/auth/tenant-branding");
        Assert.Equal("widget", brand!["data"]!["siteKey"]!.ToString());
        Assert.Equal("TURNSTILE", brand["data"]!["captchaMode"]!.ToString());
        foreach (var value in new[] { "", "declined", "approved" })
        {
            var result = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { account = server.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Bootstrap:Account"], password = isolated.Password, challengeResponse = value });
            Assert.Equal(value == "approved" ? 200 : 400, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task WaveOneSessionsAndAvatars()
    {
        await Login();
        var tenantId = Id(await CreateTenant());
        await Switch(tenantId);
        var member = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "member", realName = "Member", initialPassword = host.Password }, 201));
        var path = "users/" + member;
        var admin = api.DefaultRequestHeaders.Authorization;
        using var form = new MultipartFormDataContent();
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var image = new ByteArrayContent(bytes);
        image.Headers.ContentType = new("image/png");
        form.Add(image, "file", "portrait.png");
        using var upload = await api.PostAsync(path + "/avatar", form);
        upload.EnsureSuccessStatusCode();
        var avatar = (await upload.Content.ReadFromJsonAsync<JsonNode>())!["data"]!;
        Assert.Equal(avatar["avatarUrl"]!.ToString(), avatar["avatar"]!.ToString());
        using var anonymous = host.CreateClient();
        using var disguised = await anonymous.GetAsync($"/api/v1/site-settings/logo/{tenantId}-{avatar["fileId"]}");
        Assert.Equal(404, (int)disguised.StatusCode);
        Assert.Equal(bytes, await api.GetByteArrayAsync(path + "/avatar"));
        Token(await Call("auth/login", new { tenantId, account = "member", password = host.Password }));
        var staff = api.DefaultRequestHeaders.Authorization;
        var profile = await Call("account/profile", new { realName = "Member", gender = 2 }, method: "PUT");
        Assert.Equal(2, Number(profile, "gender"));
        Assert.True(profile["hasAvatar"]!.GetValue<bool>());
        await Call("account/avatar", method: "DELETE");
        Assert.False((await Call("auth/me"))["hasAvatar"]!.GetValue<bool>());
        await Call(path + "/sessions", status: 403);
        api.DefaultRequestHeaders.Authorization = admin;
        Assert.Equal(1, Number(await Call("users/sessions?keyword=member"), "total"));
        var sid = (await Call(path + "/sessions"))[0]!["sid"]!.ToString();
        await Call(path + "/sessions/" + sid, method: "DELETE");
        api.DefaultRequestHeaders.Authorization = staff;
        await Call("auth/me", status: 401);
    }

    [Fact]
    public async Task WaveOneOutOfRangeApprovalIsNotATodo()
    {
        await Login();
        var tenantId = Id(await CreateTenant());
        await Switch(tenantId);
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "review", name = "Review", dataScope = 1,
            permissionCodes = new[] { "notice.view", "notice.approve" },
            permissionScopes = new[] { new { permissionCode = "notice.approve", dataScope = 4 } } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "staff", realName = "Staff", initialPassword = host.Password, roleIds = new[] { role } }, 201);
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        var notice = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Review", content = "Scope" }, 201);
        Token(await Call("auth/login", new { tenantId, account = "staff", password = host.Password }));
        Assert.Equal(0, await Pending());
        Assert.Equal(0, Number(await Call("notifications/unread-count"), "unreadCount"));
        await Call("notices/" + Id(notice) + "/approve", Revision(notice), 403);
    }
}
