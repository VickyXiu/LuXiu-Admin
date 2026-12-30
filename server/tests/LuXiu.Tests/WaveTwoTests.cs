using LuXiu.Core;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private async Task<JsonNode> NewOwner(int kind = 1)
    {
        await Login();
        var tenant = await CreateTenant(kind, host.Password);
        Token(await Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = host.Password }));
        return tenant;
    }

    private async Task<JsonNode> OverridePolicy(string code, string value, int status = 200)
    {
        var items = (await Call("parameters?keyword=" + code))["items"]!.AsArray();
        var row = items.Single(i => i!["code"]!.ToString() == code)!;
        row["defaultValue"] = value;
        return await Call("parameters/" + Id(row), row, status, "PUT");
    }

    [Fact]
    public async Task WaveTwoPoliciesAndPublicFlags()
    {
        var tenant = await NewOwner();
        var tenantId = Id(tenant);
        var branding = await Call("auth/tenant-branding?host=" + tenant["host"]);
        Assert.False(branding["isPlatform"]!.GetValue<bool>());
        Assert.False(branding["tenants"]![0]!["isPlatform"]!.GetValue<bool>());
        var admin = api.DefaultRequestHeaders.Authorization;
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "ordinary", realName = "Staff", initialPassword = host.Password }, 201);
        await OverridePolicy("auth.session_admin", "NO", 400);
        await OverridePolicy("notice.home_count", "11", 400);
        await OverridePolicy("auth.logout_mode", "CURRENT");
        foreach (var policy in new[] { "SELF", "ALL", "BOTH" })
        {
            api.DefaultRequestHeaders.Authorization = admin;
            await OverridePolicy("auth.session_admin", policy);
            var login = await Call("auth/login", new { tenantId, account = "ordinary", password = host.Password });
            Assert.Equal(policy, login["user"]!["sessionAdmin"]!.ToString());
            Token(login);
            await Call("parameters", status: 403);
            var me = await Call("auth/me");
            Assert.Equal("CURRENT", me["logoutMode"]!.ToString());
            Assert.Equal(policy, me["sessionAdmin"]!.ToString());
        }
    }

    [Fact]
    public async Task WaveTwoRestoreAndReminderSettings()
    {
        await Login();
        // 自定义参数也参与分页，不能假定全部内置项都在第一页。
        const int pageSize = 100;
        var settings = await Call($"parameters?pageSize={pageSize}");
        var items = settings["items"]!.AsArray().ToList();
        for (var offset = pageSize; offset < Number(settings, "total"); offset += pageSize)
            items.AddRange((await Call($"parameters?pageSize={pageSize}&page={offset / pageSize + 1}"))["items"]!.AsArray());
        var builtIns = items.Where(i => i!["builtIn"]!.GetValue<bool>()).ToDictionary(i => i!["code"]!.ToString(), i => i!);
        Assert.Equal(102, builtIns.Count);
        foreach (var code in new[] { "oa.remind_seconds", "oa.sla_scan_ms", "oa.webhook_retries" })
        {
            Assert.Equal("oa", builtIns[code]["groupCode"]!.ToString());
            Assert.True(builtIns[code]["isTenantOverridable"]!.GetValue<bool>());
        }
        var row = builtIns["notice.home_count"];
        var path = "parameters/" + Id(row);
        row["defaultValue"] = "4";
        var changed = await Call(path, row, method: "PUT");
        Assert.Equal("PLATFORM", changed["source"]!.ToString());
        Assert.Equal("4", (await Call(path))["defaultValue"]!.ToString());
        var tenant = await CreateTenant(2, host.Password);
        var admin = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = host.Password }));
        await Call("expiry-reminders", new { days = new[] { 8, 8, 1 }, channel = "EMAIL" }, method: "PUT");
        await Call("expiry-reminders", new { days = new[] { 99 }, channel = "BAD" }, 400, "PUT");
        Assert.Equal(8, (await Call("expiry-reminders"))["days"]![0]!.GetValue<int>());
        api.DefaultRequestHeaders.Authorization = admin;
        Assert.Equal("EMAIL", (await Call("tenants/" + Id(tenant) + "/expiry-plan"))["channel"]!.ToString());
    }

    [Fact]
    public async Task PublicDictionaryProtectionIsPersistedAtCreation()
    {
        // 受保护的类型不能删除，单独建库避免影响其他用例的种子数量。
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        const string code = "protected_material";
        var created = await client.Call("dict-types", new { isTenant = "Y", orderNo = 0, status = 1, code, name = "Material", sysFlag = "Y" }, 201);
        var path = "dict-types/" + Id(created);
        Assert.Equal("Y", created["sysFlag"]!.ToString());
        Assert.Equal("Y", (await client.Call(path))["sysFlag"]!.ToString());
        var edit = new { isTenant = "Y", orderNo = 0, code, name = "Metals", sysFlag = "N", status = 1, version = 0 };
        await client.Call(path, edit with { code = "other_material" }, 409, "PUT");
        await client.Call(path, edit with { status = 2 }, 409, "PUT");
        await client.Call(path, new { sysFlag = "N", orderNo = 0, status = 1, code, name = "Metals", isTenant = "N", version = 0 }, 409, "PUT");
        await client.Call(path, edit, method: "PUT");
        Assert.Equal("Y", (await client.Call(path))["sysFlag"]!.ToString());
        await client.Call(path, status: 409, method: "DELETE");

        const string other = "custom_material";
        await client.Call("dict-types", new { isTenant = "Y", orderNo = 0, status = 1, code = other, name = "Custom", sysFlag = "X" }, 400);
        await client.Call("dict-types", new { isTenant = "Y", orderNo = 0, code = other, name = "Custom", sysFlag = "Y", status = 2 }, 409);
    }

    [Fact]
    public async Task PublicDictionaryProtectionCanBeEnabledButNotRemovedOnEdit()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        const string code = "custom_material";
        var created = await client.Call("dict-types", new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code, name = "Custom" }, 201);
        Assert.Equal("N", created["sysFlag"]!.ToString());
        var path = "dict-types/" + Id(created);
        var edit = new { isTenant = "Y", orderNo = 0, code, name = "Material", sysFlag = "Y", status = 1, version = 0 };
        await client.Call(path, edit with { status = 2 }, 409, "PUT");
        Assert.Equal("Y", (await client.Call(path, edit, method: "PUT"))["sysFlag"]!.ToString());
        Assert.Equal("Y", (await client.Call(path))["sysFlag"]!.ToString());
        await client.Call(path, edit with { version = 1, sysFlag = "N" }, method: "PUT");
        Assert.Equal("Y", (await client.Call(path))["sysFlag"]!.ToString());
        await client.Call(path, status: 409, method: "DELETE");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WaveTwoPrivateDictionary(int kind)
    {
        await Login();
        var first = Id(await CreateTenant(kind));
        var second = Id(await CreateTenant(kind));
        await Switch(first);
        var code = "materials2";
        var created = await Call("dict-types", new { isTenant = "Y", orderNo = 0, status = 1, code, name = "Material", sysFlag = "Y" }, 201);
        Assert.Equal("N", created["sysFlag"]!.ToString());
        var dictTypeId = Id(created);
        var option = Id(await Call("dict-items", new { ownerScope = "TENANT", orderNo = 0, status = 1, dictTypeId, label = "Metal", value = "A", code = "a", isDefault = true }, 201));
        await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId, label = "Paper", value = "B", code = "a" }, 409);
        await Call("dict-items", new { ownerScope = "TENANT", orderNo = 0, status = 1, dictTypeId, label = "Paper", value = "B", code = "b", isDefault = true }, 201);
        await Call("content-translations", new { entityName = "SysDictData", entityId = option,
            fieldName = "label", translations = new[] { new { langCode = "en-US", content = "Steel" } } }, method: "PUT");
        Language("en-US");
        var rows = (await Call("dicts/all?codes=" + code))[code]!.AsArray();
        Assert.Single(rows, x => x!["isDefault"]!.GetValue<bool>());
        Assert.Contains(rows, x => x!["label"]!.ToString() == "Steel");
        await Switch(second);
        await Call($"content-translations?entityName=SysDictData&entityId={option}&fieldName=label", status: 404);
        Assert.Null((await Call("dicts/all"))[code]);
        await Call("dict-types/" + dictTypeId, status: 404);
        await Call("dict-types", new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code, name = "Other" }, 201);
        await Switch(first);
        await Call("dict-types/" + dictTypeId, new { isTenant = "Y", orderNo = 0, code, name = "Metals", sysFlag = "Y", status = 2, version = 0 }, method: "PUT");
        Assert.Equal("N", (await Call("dict-types/" + dictTypeId))["sysFlag"]!.ToString());
        Assert.Null((await Call("dicts/all"))[code]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ContentTranslationForTenantDictionaryLabelRoundTrips(int kind)
    {
        await NewOwner(kind);
        var dictTypeId = Id(await Call("dict-types", new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code = "materials", name = "Materials" }, 201));
        var entityId = Id(await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId, label = "金属", value = "metal" }, 201));
        var query = $"content-translations?entityName=SysDictData&entityId={entityId}&fieldName=label";
        Assert.Empty((await Call(query)).AsArray());
        var saved = Assert.Single((await Call("content-translations", new
        {
            entityName = "SysDictData", entityId, fieldName = "label",
            translations = new[] { new { langCode = "en-US", content = "Metal" } }
        }, method: "PUT")).AsArray())!;
        var row = Assert.Single((await Call(query)).AsArray())!;
        Assert.Equal(Id(saved), Id(row));
        Assert.Equal("SysDictData", row["entityName"]!.ToString());
        Assert.Equal(entityId, row["entityId"]!.ToString());
        Assert.Equal("label", row["fieldName"]!.ToString());
        Assert.Equal("en-US", row["langCode"]!.ToString());
        Assert.Equal("Metal", row["content"]!.ToString());
        Language("en-US");
        Assert.Equal("Metal", (await Call("dicts/all?codes=materials"))["materials"]![0]!["label"]!.ToString());
    }

    [Fact]
    public async Task WaveTwoDraftPublicationAndLanguageSelection()
    {
        await Login();
        var code = "pt-BR";
        var pt = Id(await Call("languages", new { active = true, weekStart = 1, direction = "LTR", isDefault = false, code, name = "Português" }, 201));
        var prefix = "languages/" + code;
        var draft = await Call(prefix + "/draft", new { version = 0, texts = new Dictionary<string,string> { ["common.add"] = "Novo" } }, method: "PUT");
        Assert.Null((await Call(prefix + "/bundle"))["texts"]!["common.add"]);
        await Call(prefix + "/publish", new { version = 0 }, 409);
        await Call(prefix + "/publish", new { version = Number(draft, "version") });
        Assert.Equal("Novo", (await Call(prefix + "/bundle"))["texts"]!["common.add"]!.ToString());
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        var seed = JsonNode.Parse(stream)!;
        var chinese = seed["zh-CN"]!.AsObject();
        var english = seed["en-US"]!.AsObject();
        Assert.Equal(3209, chinese.Count);
        Assert.Equal(chinese.Select(t => t.Key).Order(), english.Select(t => t.Key).Order());
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            var bundle = (await Call($"languages/{language}/bundle"))["texts"]!;
            Assert.All(bundle.AsObject(), item =>
            {
                Assert.Equal(item.Key.Trim(), item.Key);
                Assert.Equal(item.Value!.ToString().Trim(), item.Value.ToString());
            });
            Assert.True(JsonNode.DeepEquals(seed[language], bundle));
            Assert.True(JsonNode.DeepEquals(bundle, (await Call($"languages/{language}/draft"))["texts"]));
        }
        await Call("languages/" + pt, new { weekStart = 1, direction = "LTR", isDefault = false, code, name = "Português", active = false }, method: "PUT");
        var tenant = await CreateTenant(1, host.Password);
        var tenantId = Id(tenant);
        var body = new { tenantId, account = "owner", password = host.Password };
        Token(await Call("auth/login", body));
        await Call("languages/tenant", new { codes = new[] { "en-US" } }, method: "PUT");
        Assert.Single((await Call("languages/active")).AsArray());
        await Call("account/language", new { code }, 400, "PUT");
        await Call("account/language", new { code = "en-US" }, method: "PUT");
        await Call("auth/logout", new { });
        api.DefaultRequestHeaders.Authorization = null;
        Assert.Single((await Call("languages/active?host=" + tenant["host"])).AsArray());
        Token(await Call("auth/login", body));
        Assert.Equal("en-US", (await Call("account/language"))["code"]!.ToString());
    }

    [Fact]
    public async Task WaveTwoMessageAndNoticeTranslations()
    {
        await NewOwner();
        await ConfigureInbox("NOTICE_APPROVAL");
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        var row = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Original", content = "Original body" }, 201);
        var path = "notices/" + Id(row);
        var revision = await Call(path + "/translations", new { version = Number(row,"version"), contentVersion = Number(row,"contentVersion"),
            translations = new[] { new { langCode = "en-US", title = "English", content = "English body" } } }, method: "PUT");
        Language("en-US");
        Assert.Equal("English", (await Call(path))["title"]!.ToString());
        Assert.Equal("Original", (await Call(path + "/translations"))["title"]!.ToString());
        await Call(path + "/approve", Revision(row), 409);
        Assert.Equal(1, Number((await Call("notifications/unread-count"))["byCategory"]!, "APPROVAL"));
        var ids = (await Call("notifications?category=APPROVAL"))["items"]!.AsArray().Select(x => Id(x!)).ToArray();
        await Call("notifications/read-all", new { category = "APPROVAL" });
        Assert.Equal(1, await Pending());
        using var single = await api.DeleteAsync("notifications/" + ids[0]);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, single.StatusCode);
        using var batch = new HttpRequestMessage(HttpMethod.Delete, "notifications")
            { Content = System.Net.Http.Json.JsonContent.Create(new { ids }) };
        using var response = await api.SendAsync(batch);
        Assert.Equal(System.Net.HttpStatusCode.MethodNotAllowed, response.StatusCode);
        var retained = (await Call("notifications?category=APPROVAL"))["items"]!.AsArray();
        Assert.Equal(ids.Order(), retained.Select(x => Id(x!)).Order());
        Assert.Equal(1, await Pending());
        await Call(path + "/approve", Revision(revision));
    }

    [Fact]
    public async Task WaveTwoSessionCap()
    {
        var tenant = await NewOwner();
        await OverridePolicy("auth.session_limit", "2");
        var login = new { tenantId = Id(tenant), account = "owner", password = host.Password };
        var old = api.DefaultRequestHeaders.Authorization;
        var next = await Call("auth/login", login);
        await Call("auth/me");
        Token(next);
        await OverridePolicy("auth.session_limit_apply", "IMMEDIATE");
        await OverridePolicy("auth.session_limit", "1");
        await Call("auth/me");
        api.DefaultRequestHeaders.Authorization = old;
        await Call("auth/me", status: 401);
    }

    [Theory]
    [InlineData("user.assign")]
    [InlineData("user.reset_password")]
    [InlineData("user.unlock")]
    [InlineData("user.manage")]
    public async Task WaveTwoSingleButtonAccess(string permission)
    {
        var tenantId = Id(await NewOwner());
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "specialist", name = "Specialist", dataScope = 1,
            permissionCodes = new[] { permission } }, 201));
        var basic = Id(await Call("roles", new { sortNo = 0, status = 1, code = "basic", name = "Basic", dataScope = 4 }, 201));
        var posId = await CreatePosition();
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "specialist", realName = "Specialist", roleIds = new[] { role }, initialPassword = host.Password }, 201);
        var target = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "person", realName = "Employee", initialPassword = host.Password }, 201));
        Token(await Call("auth/login", new { tenantId, account = "specialist", password = host.Password }));
        Assert.Contains(Flatten(await Call("menus/my")), m => m["routePath"]!.ToString() == "/users");
        Assert.Contains((await Call("users"))["items"]!.AsArray(), x => Id(x!) == target);
        await Call("users/" + target);
        await Call("positions/options");
        await Call("orgs/tree");
        await Call("roles/options");
        int Status(string action) => action == permission || permission == "user.manage" ? 200 : 403;
        var path = "users/" + target;
        await Call(path + "/roles", new { roleIds = new[] { basic } }, Status("user.assign"), "PUT");
        await Call(path + "/reset-password", new { }, Status("user.reset_password"));
        await Call(path + "/unlock", new { }, Status("user.unlock"));
        if (permission != "user.manage")
        {
            await Call("exports/users", new { }, 403);
            await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "next", realName = "Next" }, 403);
        }
    }

    [Fact]
    public async Task WaveTwoCredentialDeliveryAndWait()
    {
        var tenantId = Id(await NewOwner());
        await OverridePolicy("auth.wait_threshold", "1");
        await OverridePolicy("auth.credential_delivery", "EMAIL");
        var account = "delivery";
        var email = Guid.NewGuid().ToString("N") + "@example.org";
        var row = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = "Employee", email }, 201);
        Assert.Equal("EMAIL_PENDING", row["delivery"]!.ToString());
        Assert.Null(row["initialPassword"]);
        var wait = await Call("auth/login", new { tenantId, account, password = "invalid" }, 429);
        Assert.Equal("LOGIN_WAIT", wait["code"]!.ToString());
        await Call("users/" + Id(row) + "/unlock", method: "POST");
        await OverridePolicy("auth.minimum_score", "5", 400);
        await OverridePolicy("auth.minimum_score", "4");
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "weak", realName = "Weak", initialPassword = new string('a', 18) }, 400);
    }

    [Fact]
    public async Task WaveTwoSnapshotAndFileRules()
    {
        var tenantId = Id(await NewOwner(2));
        await OverridePolicy("file.allowed_extensions", "pdf,txt");
        await UploadForm("files/upload", [1, 2, 3], "data.xlsx", "bizType", "office", 400);
        await OverridePolicy("notice.audience_children", "1");
        await OverridePolicy("notice.audience_mode", "SNAPSHOT");
        var root = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "root", name = "HQ" }, 201));
        var child = Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code = "branch", name = "Branch", parentId = root }, 201));
        var staff = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "receiver", realName = "Employee", orgId = child, initialPassword = host.Password }, 201));
        await OverridePolicy("notice.receipt_mode", "MANUAL");
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Memo", content = "Text", audienceType = "ORG",
            audienceIds = new[] { root } }, 201);
        await Call("notices/" + Id(draft) + "/publish", Revision(draft));
        var other = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "other", name = "Other" }, 201));
        await Call("users/transfer", new { targetOrgId = other, userIds = new[] { staff } });
        Token(await Call("auth/login", new { tenantId, account = "receiver", password = host.Password }));
        Assert.Equal(1, Number(await Call("notices/mine"), "total"));
        Assert.Single((await Call("workbench/summary"))["recentNotices"]!.AsArray());
    }

    [Fact]
    public async Task WaveTwoReferencedNoticeOptionRespectsDisablePolicy()
    {
        await NewOwner(2);
        var dictTypeId = Id((await Call("dict-types?keyword=notice_type"))["items"]![0]!);
        var input = new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId, value = "LOCAL_EVENT", label = "Event" };
        var row = await Call("dict-items", input, 201);
        var path = "dict-items/" + Id(row);
        await Call("notices", new { priority = "NORMAL", audienceType = "ALL", title = "Staff", content = "Meeting", noticeType = input.value }, 201);
        var disable = new { input.ownerScope, isDefault = false, orderNo = 0, dictTypeId, input.value, input.label, status = 2, version = 0 };
        await OverridePolicy("dict.allow_disable_referenced", "0");
        await Call(path, disable, 409, "PUT");
        await OverridePolicy("dict.allow_disable_referenced", "1");
        await Call(path, disable, method: "PUT");
        await Call(path, status: 409, method: "DELETE");
        Assert.DoesNotContain((await Call("dicts/all?codes=notice_type"))["notice_type"]!.AsArray(),
            x => x!["value"]!.ToString() == input.value);
    }
}
