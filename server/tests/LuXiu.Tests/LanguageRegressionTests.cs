using System.Net.Http.Json;
using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public partial class ApiTests
{
    private static readonly string[] RoundTrip = ["zh-CN", "en-US", "zh-CN"];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BundleOverriddenKeysUniteDraftAndPublishedChangesAndRemovals(int kind)
    {
        const string path = "languages/zh-CN/";
        static void CheckKeys(JsonNode bundle, params string[] expected) =>
            Assert.Equal(expected, bundle["overriddenKeys"]!.AsArray().Select(k => k!.GetValue<string>()));
        async Task<JsonNode> Edit(JsonNode draft, Dictionary<string, string?> texts) =>
            await Call(path + "draft", new { version = Number(draft, "version"), texts }, method: "PUT");

        await Login();
        CheckKeys(await Call(path + "draft"));
        CheckKeys(await Call(path + "bundle"));
        var tenant = await CreateTenant(kind, host.Password);
        Token(await Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = host.Password }));
        var initial = await Call(path + "draft");
        CheckKeys(initial);
        CheckKeys(await Call(path + "bundle"));
        var draft = await Edit(initial, new() { ["common.refresh"] = "更新", ["common.loading"] = "读取中" });
        CheckKeys(draft, "common.loading", "common.refresh");
        CheckKeys(await Call(path + "bundle"), "common.loading", "common.refresh");
        Assert.DoesNotContain("common.cancel", draft["overriddenKeys"]!.AsArray().Select(k => k!.ToString()));
        var published = await Call(path + "publish", new { version = Number(draft, "version") });
        CheckKeys(published, "common.loading", "common.refresh");
        var reset = await Call(path + "bundle/reset?key=common.loading&version=" + Number(published, "version"), method: "POST");
        CheckKeys(reset, "common.refresh");
        CheckKeys(await Call(path + "bundle"), "common.refresh");
        CheckKeys(await Call(path + "bundle/reset", method: "POST"));
        CheckKeys(await Call(path + "bundle"));

        // 发布版保留删除和改值，草稿将其还原并另做增删。两种读取都应得到相同的可恢复键集合。
        draft = await Edit(await Call(path + "draft"), new() { ["common.loading"] = null, ["common.refresh"] = "重新加载" });
        published = await Call(path + "publish", new { version = Number(draft, "version") });
        draft = await Edit(published, new()
        {
            ["common.loading"] = initial["texts"]!["common.loading"]!.ToString(),
            ["common.refresh"] = initial["texts"]!["common.refresh"]!.ToString(),
            ["common.cancel"] = null, ["custom.onlyDraft"] = "草稿"
        });
        CheckKeys(draft, "common.cancel", "common.loading", "common.refresh", "custom.onlyDraft");
        var live = await Call(path + "bundle");
        CheckKeys(live, "common.cancel", "common.loading", "common.refresh", "custom.onlyDraft");
        Assert.Null(live["texts"]!["custom.onlyDraft"]);
        Assert.Null(live["texts"]!["common.loading"]);
        Assert.NotNull(live["texts"]!["common.cancel"]);
        CheckKeys(await Call(path + "bundle/reset?key=common.loading", method: "POST"),
            "common.cancel", "common.refresh", "custom.onlyDraft");
        CheckKeys(await Call(path + "bundle/reset", method: "POST"));
    }

    [Fact]
    public async Task TranslationOptionsRequireLanguageManagement()
    {
        const string path = "lang-texts/error-options";
        const string menus = "lang-texts/menu-options";
        Assert.Equal(ErrorCodes.Unauthorized, (await Call(path, status: 401))["code"]!.ToString());
        Assert.Equal(ErrorCodes.Unauthorized, (await Call(menus, status: 401))["code"]!.ToString());
        var tenantId = Id(await NewOwner());
        var posId = await CreatePosition();
        foreach (var (account, permission) in new[] { ("reader", "dict.view"), ("translator", "languages.manage") })
        {
            var role = await Call("roles", new { code = account, name = account, dataScope = 4, sortNo = 0,
                status = 1, permissionCodes = new[] { permission } }, 201);
            await Call("users", new { account, realName = account, posId, roleIds = new[] { Id(role) },
                employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, status = 1, initialPassword = host.Password }, 201);
        }

        Token(await Call("auth/login", new { tenantId, account = "reader", password = host.Password }));
        Assert.Equal(ErrorCodes.Forbidden, (await Call(path, status: 403))["code"]!.ToString());
        Assert.Equal(ErrorCodes.Forbidden, (await Call(menus, status: 403))["code"]!.ToString());
        Token(await Call("auth/login", new { tenantId, account = "translator", password = host.Password }));
        Assert.Equal(ErrorCatalog.All.Count, (await Call(path)).AsArray().Count);
        await Call("menus", status: 403);
        Assert.NotEmpty((await Call(menus)).AsArray());
    }

    [Fact]
    public async Task TranslationMenusAndLabelsRespectCompanyGrantsEvenWhenSuperAdminIsActing()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var systemHttp = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        var catalog = db.Main.Rows<Menu>().ToList();
        string MenuId(string code) => catalog.Single(m => m.Code == code).Id.ToString();
        const string options = "lang-texts/menu-options";
        const string list = "lang-texts?entityName=SysMenu&entityId=";
        static object Input(string id, string content) => new
            { entityName = "SysMenu", entityId = id, fieldName = "title", langCode = "en-US", content };
        var messages = MenuId("messages");
        var translation = await system.Call("lang-texts", Input(messages, "Message desk"), 201);
        var detail = "lang-texts/" + Id(translation);
        var hidden = new Dictionary<string, string>();
        foreach (var code in new[] { "menus", "home", "dept", "dept.manage" })
        {
            var id = MenuId(code);
            hidden[id] = Id(await system.Call("lang-texts", Input(id, "Hidden " + code), 201));
        }
        var companies = new[] { await OpenCompany(isolated, system, db, 1), await OpenCompany(isolated, system, db, 2) };
        using var sharedHttp = companies[0].Client.api;
        using var dedicatedHttp = companies[1].Client.api;
        var dept = await system.Call("menus/" + MenuId("dept"));
        dept["status"] = 2;
        await system.Call("menus/" + Id(dept), dept, method: "PUT");
        system.Language("en-US");
        var all = (await system.Call(options)).AsArray();
        Assert.Equal(catalog.OrderBy(m => m.SortNo).ThenBy(m => m.Id).Select(m => m.Id.ToString()), all.Select(m => Id(m!)));
        Assert.All(all, m => Assert.Equal(new[] { "id", "parentId", "sortNo", "title" }, m!.AsObject().Select(p => p.Key).Order()));
        foreach (var (client, store) in companies)
        {
            await client.Call("menus", status: 403);
            var before = (await client.Call(options)).AsArray().Select(m => Id(m!)).ToHashSet();
            Assert.Contains(MenuId("home"), before);
            Assert.DoesNotContain(MenuId("dept"), before);
            Assert.DoesNotContain(MenuId("dept.manage"), before);
            var path = $"tenants/{store.Owner}/feature-grants";
            var grant = await system.Call(path);
            var selected = grant["grantedMenuIds"]!.AsArray().Select(x => x!.ToString()).ToArray();
            var removed = hidden.Keys.Intersect(selected).ToArray();
            await system.Call(path, new { grantedMenuIds = selected.Except(removed),
                confirmedRemovedMenuIds = removed, version = Number(grant, "version") }, method: "PUT");
            client.Language("en-US");
            var nodes = (await client.Call(options)).AsArray();
            Assert.Equal(selected.Except(removed).Order(), nodes.Select(m => Id(m!)).Order());
            var option = nodes.Single(m => Id(m!) == messages)!;
            Assert.Equal("Message desk", option["title"]!.ToString());
            Assert.Contains(nodes, m => Id(m!) == option["parentId"]!.ToString());
            foreach (var (id, textId) in hidden)
            {
                Assert.DoesNotContain(nodes, m => Id(m!) == id);
                Assert.Empty((await client.Call(list + id))["items"]!.AsArray());
                await client.Call("lang-texts/" + textId, status: 404);
                await client.Call("lang-texts", Input(id, "No access"), 403);
            }
            await client.Call("lang-texts/batch", new
            {
                entityName = "SysMenu", entityId = MenuId("home"), fieldName = "title",
                translations = new[] { new { langCode = "en-US", content = "No access" } }
            }, 403, "PUT");
            var localTitle = client == companies[0].Client ? "Shared inbox" : "Dedicated inbox";
            await client.Call(detail, Input(messages, localTitle), method: "PUT");
            foreach (var language in RoundTrip)
            {
                client.Language(language);
                var expected = language == "en-US" ? localTitle : "站内消息中心";
                Assert.Equal(expected, (await client.Call(options)).AsArray().Single(m => Id(m!) == messages)!["title"]!.ToString());
                var item = Assert.Single((await client.Call(list + messages))["items"]!.AsArray())!;
                Assert.Equal(expected, item["targetLabel"]!.ToString());
                Assert.Equal(expected, (await client.Call(detail))["targetLabel"]!.ToString());
                Assert.Equal(localTitle, item["content"]!.ToString());
            }
            Assert.Equal("Message desk", (await system.Call(detail))["targetLabel"]!.ToString());
            await system.Switch(store.Owner.ToString());
            Assert.Equal(nodes.Select(m => Id(m!)), (await system.Call(options)).AsArray().Select(m => Id(m!)));
            Assert.Equal(localTitle, (await system.Call(detail))["targetLabel"]!.ToString());
            await system.Call("lang-texts/" + hidden[MenuId("menus")], status: 404);
            await system.Switch("0");
        }
    }

    [Fact]
    public async Task TranslationLabelsResolveDictionaryAndErrorTargetsWithoutIdFallback()
    {
        await NewOwner();
        var type = (await Call("dict-types?keyword=org_type"))["items"]![0]!;
        var item = (await Call("dict-items?dictTypeId=" + Id(type)))["items"]![0]!;
        var error = ErrorCatalog.All[ErrorCodes.PageInvalid];
        (string Entity, string Id, string Field, string Content, string? Chinese, string? English)[] targets =
        [
            ("SysDictType", Id(type), "name", "Office types", "组织类型", "Office types"),
            ("SysDictData", Id(item), "label", "Head office", "集团", "Head office"),
            ("SysErrorCode", "0", ErrorCodes.PageInvalid, "Page out of range.", error.Chinese, error.English),
            ("SysDictData", "987654321012345678", "label", "Missing option", null, null),
            ("CustomEntity", "987654321012345678", "name", "Other", null, null)
        ];
        foreach (var (entityName, entityId, fieldName, content, zh, en) in targets)
        {
            var saved = await Call("lang-texts", new { entityName, entityId, fieldName, langCode = "en-US", content }, 201);
            foreach (var language in new[] { "zh-CN", "en-US" })
            {
                Language(language);
                var list = await Call($"lang-texts?entityName={entityName}&entityId={entityId}&fieldName={fieldName}");
                var row = Assert.Single(list["items"]!.AsArray())!;
                var detail = await Call("lang-texts/" + Id(saved));
                Assert.Equal(language == "en-US" ? en : zh, row["targetLabel"]?.ToString());
                Assert.Equal(row["targetLabel"]?.ToString(), detail["targetLabel"]?.ToString());
            }
        }
    }

    [Fact]
    public async Task TranslationErrorOptionsExposeEveryBuiltInTemplateInTheRequestLanguage()
    {
        await Login();
        foreach (var language in RoundTrip)
        {
            Language(language);
            var options = (await Call("lang-texts/error-options")).AsArray();
            Assert.Equal(242, options.Count);
            Assert.DoesNotContain(options, x => x!["value"]!.ToString() is "MENU_SCOPE_INVALID" or "PLATFORM_TENANT_PROTECTED");
            Assert.Equal(ErrorCatalog.All.Keys.Order(StringComparer.Ordinal), options.Select(o => o!["value"]!.GetValue<string>()));
            var labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var option in options)
            {
                var row = option!.AsObject();
                Assert.Equal(2, row.Count);
                var code = row["value"]!.GetValue<string>();
                var label = row["label"]!.GetValue<string>();
                Assert.False(string.IsNullOrWhiteSpace(code));
                Assert.False(string.IsNullOrWhiteSpace(label));
                Assert.True(labels.Add(label), code);
                var definition = ErrorCatalog.All[code];
                Assert.Equal(language == "en-US" ? definition.English : definition.Chinese, label);
            }
        }
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task ParameterOptionsLocalizeEveryAllowedValueAndKeepTheOriginalCodes(string language)
    {
        Language(language);
        await Login();
        var english = language == "en-US";
        var choices = new Dictionary<string, JsonNode>();
        for (var page = 1; ; page++)
        {
            var result = await Call($"parameters?page={page}&pageSize=40");
            foreach (var row in result["items"]!.AsArray())
            {
                if (row!["allowedValues"] is not JsonArray { Count: > 0 } values)
                {
                    Assert.Null(row["optionLabels"]);
                    continue;
                }
                var code = row["code"]!.ToString();
                choices.Add(code, row);
                var labels = Assert.IsType<JsonObject>(row["optionLabels"]);
                Assert.Equal(values.Count, labels.Count);
                foreach (var value in values)
                {
                    var key = value!.ToString();
                    var label = labels[key]?.ToString();
                    Assert.False(string.IsNullOrWhiteSpace(label), $"{code}/{key}");
                    Assert.NotEqual(key, label);
                    Assert.DoesNotContain("parameters.", label);
                }
            }
            if (page * 40 >= Number(result, "total")) break;
        }
        Assert.Equal(24, choices.Count);
        string Label(string code, string value) => choices[code]["optionLabels"]![value]!.ToString();
        Assert.Equal(english ? "At next sign-in" : "下次登录", Label("auth.session_limit_apply", "NEXT_LOGIN"));
        Assert.Equal(english ? "Immediately" : "立即生效", Label("auth.session_limit_apply", "IMMEDIATE"));
        Assert.Equal(english ? "New sessions only" : "仅新会话", Label("auth.session_time_apply", "NEW_ONLY"));
        Assert.Equal(english ? "Deliver manually" : "手动交付", Label("auth.credential_delivery", "MANUAL"));
        Assert.Equal(english ? "Keep the original owner" : "保留原归属", Label("org.transfer_asset_owner", "KEEP"));
        Assert.Equal(english ? "Company" : "公司", Label("org.root_type", "201"));
        var entry = choices["auth.session_limit_apply"];
        var detail = await Call("parameters/" + Id(entry));
        Assert.True(JsonNode.DeepEquals(entry["optionLabels"], detail["optionLabels"]));
        Assert.Equal(entry["defaultValue"]!.ToString(), detail["defaultValue"]!.ToString());
        Assert.Equal("会话上限变更生效方式", detail["name"]!.ToString());
    }

    [Fact]
    public async Task SignedParameterOptionsPreserveLabelsAndAcceptOnlyStoredValues()
    {
        await NewOwner();
        string[] scopes = ["tenant.parameter.list", "tenant.parameter.update"];
        var policies = (await Call("open-api/settings")).AsArray();
        foreach (var scope in scopes)
        {
            var policy = policies.Single(p => p!["code"]!.ToString() == scope)!;
            policy["enabled"] = true;
            await Call("open-api/settings/" + scope, policy, method: "PUT");
        }
        var app = await Call("open-api/apps", new { status = 1, name = "Parameter labels", rateLimitPerMin = 30, allowedScopes = scopes }, 201);
        const string code = "org.transfer_asset_owner";
        var list = await InvokeOpen(app, "tenant.parameter.list", query: "?keyword=" + code);
        Assert.Equal(200, list.Status);
        var item = Assert.Single(list.Data!["items"]!.AsArray())!;
        Assert.Equal("迁移到目标组织", item["optionLabels"]?["MOVE"]?.ToString());
        var version = Rev(item);
        var invalid = await InvokeOpen(app, "tenant.parameter.update", new { value = "迁移到目标组织", version }, id: code);
        Assert.Equal(400, invalid.Status);
        Assert.Equal(ErrorCodes.ParameterInvalid, invalid.Code);
        var update = await InvokeOpen(app, "tenant.parameter.update", new { value = "MOVE", version }, id: code);
        Assert.Equal(200, update.Status);
        Assert.Equal("MOVE", update.Data!["effectiveValue"]!.ToString());
        Assert.True(JsonNode.DeepEquals(item["optionLabels"], update.Data["optionLabels"]));
    }

    [Fact]
    public async Task ReadOnlyParameterUsesTenantTranslationsWithoutAllowingOverrides()
    {
        await NewOwner(2);
        Language("en-US");
        var org = (await Call("dicts/all?codes=org_type"))["org_type"]!.AsArray().Single(v => v!["value"]!.ToString() == "201")!;
        await Call("content-translations", new { entityName = "SysDictData", entityId = Id(org), fieldName = "label",
            translations = new[] { new { langCode = "en-US", content = "Our company" } } }, method: "PUT");
        var row = (await Call("parameters?keyword=org.root_type"))["items"]![0]!;
        Assert.Equal("Our company", row["optionLabels"]?["201"]?.ToString());
        var path = "parameters/" + Id(row);
        var detail = await Call(path);
        Assert.Equal("Our company", detail["optionLabels"]?["201"]?.ToString());
        detail["defaultValue"] = "201";
        var denied = await Call(path, detail, 403, "PUT");
        Assert.Equal(ErrorCodes.ParameterOverrideForbidden, denied["code"]!.ToString());
        Assert.Equal("Our company", (await Call(path))["optionLabels"]?["201"]?.ToString());
        using var csv = await api.PostAsJsonAsync("exports/parameters", new { format = "csv", keyword = "org.root_type" });
        csv.EnsureSuccessStatusCode();
        Assert.Contains("Our company", await csv.Content.ReadAsStringAsync());
        await Login();
        var system = (await Call("parameters?keyword=org.root_type"))["items"]![0]!;
        Assert.Equal("Company", system["optionLabels"]?["201"]?.ToString());
    }

    private static async Task<JsonNode> CheckError(HttpResponseMessage response, string language, string code)
    {
        using (response)
        {
            var template = ErrorCatalog.All[code];
            Assert.Equal(template.Status, (int)response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(language, Assert.Single(response.Content.Headers.ContentLanguage));
            Assert.Contains("Accept-Language", response.Headers.Vary);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
            Assert.Equal(code, body["code"]!.ToString());
            Assert.NotEmpty(body["traceId"]!.ToString());
            var details = body["details"]!.AsObject().ToDictionary(p => p.Key, p => (object)p.Value!.ToString());
            var expected = new BuiltInErrorMessageLocalizer().Localize(code, language, details);
            Assert.Equal(expected, body["message"]!.ToString());
            Assert.DoesNotContain("{", expected);
            return body;
        }
    }

    [Fact]
    public async Task AnonymousErrorsFollowTheLoginPageLanguage()
    {
        api.DefaultRequestHeaders.Add("Origin", "http://127.0.0.1:5174");
        foreach (var lang in RoundTrip)
        {
            Language(lang);
            await CheckError(await api.GetAsync("auth/me"), lang, ErrorCodes.Unauthorized);
            await CheckError(await api.GetAsync("open/orgs"), lang, ErrorCodes.OpenTimestamp);
            await CheckError(await api.GetAsync("unregistered"), lang, ErrorCodes.EndpointNotFound);
            await CheckError(await api.GetAsync("auth/login"), lang, ErrorCodes.MethodNotAllowed);
            await CheckError(await api.PostAsync("auth/login", new StringContent("private-input")), lang, ErrorCodes.UnsupportedMediaType);
            var bad = await CheckError(await api.PostAsync("auth/login",
                new StringContent("{", System.Text.Encoding.UTF8, "application/json")), lang, ErrorCodes.RequestBodyInvalid);
            Assert.Empty(bad["details"]!.AsObject());
        }

    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task AuthenticatedErrorsKeepStatusAndSafeDetails(string lang)
    {
        Language(lang);
        await Login();
        var length = await CheckError(await api.GetAsync("tenants?pageSize=9999"), lang, ErrorCodes.PageSizeInvalid);
        Assert.Equal(100, Number(length["details"]!, "max"));
        var bad = await CheckError(await api.PostAsJsonAsync("exports/tenants", new { pageSize = "private-input" }),
            lang, ErrorCodes.ModelValidationFailed);
        Assert.DoesNotContain("private-input", bad.ToString());
        await CheckError(await api.PostAsJsonAsync("exports/tenants?format=other", new { }), lang, ErrorCodes.SheetInvalid);
        await CheckError(await api.PostAsJsonAsync("reports/1/query", new { }), lang, ErrorCodes.NotFound);
        await CheckError(await api.PostAsJsonAsync("reports/1/export", new { }), lang, ErrorCodes.NotFound);
        await NewOwner();
        await CheckError(await api.GetAsync("org-imports/template?kind=unknown"), lang, ErrorCodes.ImportKindInvalid);
        await CheckError(await api.GetAsync("files/1/download"), lang, ErrorCodes.NotFound);
        await CheckError(await api.GetAsync("tenants"), lang, ErrorCodes.Forbidden);
        var roles = Flatten(await Call("roles/grantable-menus")).Single(node => node["code"]!.ToString() == "role");
        Assert.Equal(lang == "en-US" ? "Roles" : "角色管理", roles["title"]!.ToString());
    }

    [Fact]
    public async Task SignOutAndSignInUseTheNewRequestLanguage()
    {
        foreach (var lang in RoundTrip)
        {
            Language(lang);
            await CheckError(await api.GetAsync("auth/me"), lang, ErrorCodes.Unauthorized);
            using var login = await api.PostAsJsonAsync("auth/login", new { account = host.SuperAccount, password = host.Password });
            login.EnsureSuccessStatusCode();
            Assert.Equal(lang, Assert.Single(login.Content.Headers.ContentLanguage));
            Token((await login.Content.ReadFromJsonAsync<JsonNode>())!["data"]!);
            using var profile = await api.GetAsync("auth/me");
            profile.EnsureSuccessStatusCode();
            Assert.Equal(lang, Assert.Single(profile.Content.Headers.ContentLanguage));
            var menu = Flatten(await Call("menus/my")).Single(n => n["code"]!.ToString() == "home");
            Assert.Equal(lang == "en-US" ? "Workspace" : "工作台", menu["title"]!.ToString());
            await CheckError(await api.GetAsync("tenants?pageSize=9999"), lang, ErrorCodes.PageSizeInvalid);
            using var logout = await api.PostAsJsonAsync("auth/logout", new { });
            logout.EnsureSuccessStatusCode();
            Assert.Equal(lang, Assert.Single(logout.Content.Headers.ContentLanguage));
            api.DefaultRequestHeaders.Authorization = null;
        }
    }

    [Fact]
    public async Task CaptchaAndLimitFollowEachRequest()
    {
        using var isolated = new Host { UseDefaultCaptcha = true };
        using var server = isolated.WithWebHostBuilder(_ => { });
        Host.SetParameter(server.Services, "captcha.issue_limit", "1");
        using var client = server.CreateClient();
        using var first = await client.GetAsync("/api/v1/auth/captcha");
        first.EnsureSuccessStatusCode();
        foreach (var lang in RoundTrip)
        {
            client.DefaultRequestHeaders.AcceptLanguage.Clear();
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(lang);
            var input = new { account = Guid.NewGuid().ToString("N"), password = Guid.NewGuid().ToString("N") };
            var error = await CheckError(await client.PostAsJsonAsync("/api/v1/auth/login", input), lang, ErrorCodes.CaptchaRequired);
            Assert.DoesNotContain(input.password, error.ToString());
            await CheckError(await client.GetAsync("/api/v1/auth/captcha"), lang, ErrorCodes.TooManyRequests);
        }
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task CommitPreservesValidatedRowsAndConsumesThePlanOnce(string lang)
    {
        Language(lang);
        await Login();
        await Switch(Id(await CreateTenant()));
        var preview = await Csv("orgs", "VALID,原始部门,,301,1,,1\r\nBAD,保留业务内容,,301,abc,,1\r\nMISSING,上级缺失,NONE,301,0,,1\r\n");
        var rows = preview["rows"]!.AsArray().Where(r => !r!["valid"]!.GetValue<bool>()).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(lang == "en-US" ? "The sortNo field has an invalid format." : "sortNo 格式不正确。", rows[0]!["reason"]!.ToString());
        var input = new { mode = "UPSERT", importToken = preview["importToken"]!.ToString(), skipErrors = true };
        var result = await Call("org-imports/commit", input);
        Assert.Equal(1, Number(result, "createdCount"));
        var failed = result["failedRows"]!.AsArray();
        Assert.True(JsonNode.DeepEquals(new JsonArray(rows.Select(row => row!.DeepClone()).ToArray()), failed));
        Assert.Equal("原始部门", (await Call("orgs/tree")).AsArray().Single(o => o!["code"]!.ToString() == "VALID")!["name"]!.ToString());
        await CheckError(await api.PostAsJsonAsync("org-imports/commit", input), lang, ErrorCodes.ImportTokenInvalid);
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en-US")]
    public async Task SeedLabelsAreLocalizedAndEditDataRemainsOriginal(string language)
    {
        Language(language);
        await Login();
        var en = language == "en-US";
        var menu = (await Call("menus?keyword=home"))["items"]![0]!;
        Assert.Equal(en ? "Workspace" : "工作台", menu["title"]!.ToString());
        Assert.Equal("工作台", (await Call("menus/" + Id(menu)))["title"]!.ToString());
        foreach (var url in new[] { "menus/my", "tenant-packages/grantable-menus" })
        {
            var nodes = Flatten(await Call(url)).ToList();
            Assert.NotEmpty(nodes);
            var icons = Assert.Single(nodes, m => m["code"]!.ToString() == "icon-library");
            Assert.Equal(en ? "Icon Library" : "图标库", icons["title"]!.ToString());
            if (url == "tenant-packages/grantable-menus")
            {
                string Title(string code) => nodes.Single(n => n["code"]!.ToString() == code)["title"]!.ToString();
                Assert.Equal(en ? "Organization" : "组织架构", Title("dept"));
                var bundle = await Call($"languages/{language}/bundle");
                foreach (var (menuCode, textKey) in new[]
                {
                    ("dept", "organization.departments.title"), ("user", "organization.users.title"),
                    ("dict", "configuration.dictionaries.title"), ("openapi-calls", "openapi.callRecords.title"),
                    ("icon-library", "devtools.icons.title"), ("t.notice", "notice.manage.title"), ("messages", "messages.center.title")
                })
                    Assert.Equal(bundle["texts"]![textKey]!.ToString(), Title(menuCode));
                Assert.Equal(en ? "Manage organization" : "维护组织", Title("dept.manage"));
                Assert.Equal(en ? "Assign roles" : "分配角色", Title("user.assign"));
                Assert.Equal(en ? "Reset password" : "重置密码", Title("user.reset_password"));
                Assert.Equal(en ? "Unlock account" : "解锁账号", Title("user.unlock"));
                Assert.Equal(en ? "Manage sessions" : "管理会话", Title("user.sessions"));
            }
            if (en)
                foreach (var node in nodes.Where(n => n["builtIn"]!.GetValue<bool>()))
                    Assert.DoesNotMatch(@"[\u4e00-\u9fff]", node["title"]!.ToString());
        }
        var type = (await Call("dict-types?keyword=org_type"))["items"]![0]!;
        Assert.Equal(en ? "Organization type" : "组织类型", type["name"]!.ToString());
        Assert.Equal("组织类型", (await Call("dict-types/" + Id(type)))["name"]!.ToString());
        var item = (await Call("dict-items?dictTypeId=" + Id(type)))["items"]![0]!;
        Assert.Equal(en ? "Group" : "集团", item["label"]!.ToString());
        Assert.Equal("集团", (await Call("dict-items/" + Id(item)))["label"]!.ToString());
        Assert.Equal(item["label"]!.ToString(), (await Call("dicts/all"))["org_type"]![0]!["label"]!.ToString());
        var shortcuts = (await Call("workbench/summary"))["shortcuts"]!.AsArray();
        Assert.NotEmpty(shortcuts);
        if (en)
            foreach (var shortcut in shortcuts) Assert.DoesNotMatch(@"[\u4e00-\u9fff]", shortcut!["title"]!.ToString());
        var types = (await Call("dict-types?pageSize=100"))["items"]!.AsArray();
        var dictionaries = await Call("dicts/all");
        foreach (var group in Dictionaries.Groups)
        {
            var row = types.Single(t => t!["code"]!.ToString() == group.Code)!;
            if (en) Assert.DoesNotMatch(@"[\u4e00-\u9fff]", row["name"]!.ToString());
            foreach (var option in group.Options)
            {
                var entry = dictionaries[group.Code]!.AsArray().Single(t => t!["value"]!.ToString() == option.Value)!;
                Assert.Equal(en ? option.English : option.Label, entry["label"]!.ToString());
            }
        }
        string Label(string code, string value) => dictionaries[code]!.AsArray()
            .Single(o => o!["value"]!.ToString() == value)!["label"]!.ToString();
        Assert.Equal(en ? "Department" : "部门", Label("org_type", "301"));
        Assert.Equal(en ? "Organization and descendants" : "本组织及以下", Label("data_scope", "2"));
        Assert.Equal(en ? "Organization" : "仅本组织", Label("data_scope", "3"));
        Assert.Equal(en ? "Custom organizations" : "自定义组织", Label("data_scope", "5"));
        Assert.Equal(en ? "Shared database (ID)" : "共享库（ID）", Label("tenant_type", "1"));
        Assert.Equal(en ? "Dedicated database (DB)" : "独立库（DB）", Label("tenant_type", "2"));
        if (en)
        {
            foreach (var path in new[] { "parameters", "ops/tasks", "menus" })
                foreach (var row in (await Call(path + "?pageSize=100"))["items"]!.AsArray())
                    if (row!["builtIn"]?.GetValue<bool>() != false)
                        Assert.DoesNotMatch(@"[\u4e00-\u9fff]", row[path == "menus" ? "title" : "name"]!.ToString());
        }
        var parameters = (await Call("parameters?keyword=site.title"))["items"]![0]!;
        Assert.Equal(en ? "Site title" : "站点标题", parameters["name"]!.ToString());
        Assert.Equal("站点标题", (await Call("parameters/" + Id(parameters)))["name"]!.ToString());
        Assert.Equal(en ? "Dictionaries" : "字典", (await Call("ops/cache/groups"))[0]!["name"]!.ToString());
        Assert.Equal(en ? "Get tenant overview" : "系统租户概览", (await Call("open-api/endpoints"))[0]!["description"]!.ToString());
        var groups = (await Call("ops/interface-docs")).AsArray();
        Assert.Contains(groups, group => group!["group"]!.ToString() == "UserAccounts");
        var docs = groups.SelectMany(g => g!["items"]!.AsArray()).ToList();
        Assert.Equal(482, docs.Count);
        Assert.DoesNotContain(docs, d => d!["path"]!.ToString() == "/api/v1/auth/tenants");
        foreach (var (path, english, chinese) in new[]
        {
            ("ops/online-users/{sid}/reveal-ip", "Reveal the sign-in IP address of an active session", "单次查看在线会话的完整登录 IP 并登记审计。"),
            ("auth/login/select-tenant", "Select a verified sign-in destination", "使用一次性选企凭证，在已通过密码验证的归属中选择一个。"),
            ("auth/login/verify-totp", "Complete sign-in with an authenticator code", "凭一次性登录凭证和六位动态口令完成二次验证。"),
            ("account/totp", "Get two-factor authentication status", "获取本人动态口令启用状态。"),
            ("account/totp/setup", "Set up an authenticator app", "为当前会话生成临时动态口令密钥，五分钟内验证后生效。"),
            ("account/totp/enable", "Enable two-factor authentication", "校验本人密码和六位动态口令，启用双因素认证。"),
            ("account/totp/disable", "Disable two-factor authentication", "校验本人密码和六位动态口令，关闭双因素认证并清除密钥。")
        })
        {
            var operation = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/" + path)!;
            Assert.Equal(en ? english : chinese, operation["summary"]!.ToString());
        }
        var resetRule = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/notification-rules/{businessType}/reset")!;
        Assert.Equal("POST", resetRule["method"]!.ToString());
        Assert.Equal("settings.manage", Assert.Single(resetRule["permissions"]!.AsArray())!.ToString());
        Assert.Equal(en ? "Restore global notification rule" : "恢复全局通知规则。", resetRule["summary"]!.ToString());
        var paths = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!["paths"]!.AsObject();
        var operations = paths.SelectMany(path => path.Value!.AsObject()
            .Where(entry => entry.Key is "get" or "post" or "put" or "patch" or "delete" or "head" or "options" or "trace")
            .Select(entry => (Method: entry.Key.ToUpperInvariant(), Path: path.Key)));
        Assert.Equal(operations.Order(), docs.Select(d => (Method: d!["method"]!.ToString(), Path: d["path"]!.ToString())).Order());
        var oaDictionaries = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/oa/definitions/dictionary-options")!;
        Assert.Equal("GET", oaDictionaries["method"]!.ToString());
        Assert.Equal("oa.definition.manage", Assert.Single(oaDictionaries["permissions"]!.AsArray())!.ToString());
        Assert.Equal(en ? "List dictionary types for approval conditions" : "列出审批条件可用的字典类型。", oaDictionaries["summary"]!.ToString());
        var errorOptions = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/lang-texts/error-options")!;
        Assert.Equal("GET", errorOptions["method"]!.ToString());
        Assert.Equal("languages.manage", Assert.Single(errorOptions["permissions"]!.AsArray())!.ToString());
        Assert.Equal(en ? "List translatable error messages" : "列出可翻译的错误提示。", errorOptions["summary"]!.ToString());
        var menuOptions = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/lang-texts/menu-options")!;
        Assert.Equal("GET", menuOptions["method"]!.ToString());
        Assert.Equal("languages.manage", Assert.Single(menuOptions["permissions"]!.AsArray())!.ToString());
        Assert.Equal(en ? "List translatable menus" : "列出可翻译的菜单节点。", menuOptions["summary"]!.ToString());
        var sourceOptions = Assert.Single(docs, d => d!["path"]!.ToString() == "/api/v1/report-datasets/source-options");
        if (en) Assert.Equal("List report dataset sources", sourceOptions!["summary"]!.ToString());
        foreach (var doc in docs)
        {
            var title = doc!["summary"]!.ToString();
            Assert.False(string.IsNullOrWhiteSpace(title));
            Assert.DoesNotMatch(@"(?i)部门|员工|\b(?:department|employee)s?\b", title);
            if (!en) continue;
            Assert.DoesNotMatch(@"[\u4e00-\u9fff]", title);
            Assert.DoesNotContain(doc["path"]!.ToString(), title);
        }
        var task = (await Call("ops/tasks?keyword=log_archive"))["items"]![0]!;
        Assert.Equal(en ? "Log archiving" : "日志归档", task["name"]!.ToString());
        var organization = (await Call("report-datasets?keyword=organization"))["items"]!.AsArray()
            .Single(row => row!["code"]!.ToString() == "organization")!;
        var expected = en ? "Organization and accounts" : "组织与账号";
        Assert.Equal(expected, organization["name"]!.ToString());
        Assert.Equal("组织与账号", (await Call("report-datasets/" + Id(organization)))["name"]!.ToString());
        var datasetOption = (await Call("reports/options"))["datasets"]!.AsArray().Single(row => Id(row!) == Id(organization));
        Assert.Equal(expected, datasetOption!["name"]!.ToString());
        var dataset = (await Call("report-datasets?keyword=org_staff_summary"))["items"]![0]!;
        Assert.Equal(en ? "Organization staffing summary" : "组织人员汇总", dataset["name"]!.ToString());
        Assert.Equal("组织人员汇总", (await Call("report-datasets/" + Id(dataset)))["name"]!.ToString());
    }

    [Fact]
    public async Task TranslationCacheTracksLanguageEditsAndInvalidPlaceholders()
    {
        await Login();
        async Task Set(string content) => await Call("lang-texts/batch", new
        {
            entityName = "SysErrorCode", entityId = "0", fieldName = ErrorCodes.PageInvalid,
            translations = new[] { new { langCode = "en-US", content } }
        }, method: "PUT");
        try
        {
            Language("en-US");
            await CheckError(await api.GetAsync("tenants?page=0"), "en-US", ErrorCodes.PageInvalid);
            await Set("Use a page from {min} to {max}.");
            foreach (var lang in RoundTrip)
            {
                Language(lang);
                using var response = await api.GetAsync("tenants?page=0");
                var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
                Assert.Equal(400, (int)response.StatusCode);
                Assert.Equal(lang, Assert.Single(response.Content.Headers.ContentLanguage));
                Assert.Equal(ErrorCodes.PageInvalid, body["code"]!.ToString());
                Assert.Equal(1, Number(body["details"]!, "min"));
                Assert.Equal(10_000_000, Number(body["details"]!, "max"));
                Assert.Equal(lang == "en-US" ? "Use a page from 1 to 10000000." : "页码应在 1 到 10000000 之间。",
                    body["message"]!.ToString());
            }
            await Set("Unknown {missingParameter}");
            Language("en-US");
            await CheckError(await api.GetAsync("tenants?page=0"), "en-US", ErrorCodes.PageInvalid);
        }
        finally { await Set(""); }
        await CheckError(await api.GetAsync("tenants?page=0"), "en-US", ErrorCodes.PageInvalid);
    }

    [Fact]
    public async Task InternalFailuresAndRetryDetailsRemainLocalizedOffline()
    {
        using var services = new ServiceCollection().AddSingleton<IErrorMessageLocalizer, BuiltInErrorMessageLocalizer>()
            .BuildServiceProvider();
        foreach (var lang in RoundTrip)
        {
            var ctx = new DefaultHttpContext { RequestServices = services };
            ctx.Request.Headers.AcceptLanguage = "de-DE, " + lang + ";q=0.8";
            ctx.Response.Body = new MemoryStream();
            var middleware = new Errors(_ => throw new InvalidOperationException("private-input"), NullLogger<Errors>.Instance);
            await middleware.InvokeAsync(ctx);
            ctx.Response.Body.Position = 0;
            var json = await JsonNode.ParseAsync(ctx.Response.Body);
            Assert.Equal(500, ctx.Response.StatusCode);
            Assert.Equal(lang, ctx.Response.Headers.ContentLanguage.ToString());
            Assert.DoesNotContain("private-input", json!.ToString());
            Assert.Equal(ErrorCodes.InternalError, json["code"]!.ToString());
            var retry = Errors.Body(ctx, new Fault(ErrorCodes.AccountLocked, ("retryAfter", 39)));
            Assert.Contains("39", retry.Message);
            Assert.Equal("39", ctx.Response.Headers.RetryAfter.ToString());
        }
        Language("zh;q=0, *;q=0.5");
        await CheckError(await api.GetAsync("unregistered"), "en-US", ErrorCodes.EndpointNotFound);
    }
}
