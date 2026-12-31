using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private static void CheckOverride(JsonNode row, bool expected)
    {
        Assert.Equal(expected, row["isOverridden"]!.GetValue<bool>());
        Assert.Equal(expected, row["canReset"]!.GetValue<bool>());
    }

    private static async Task<(ApiTests Client, Store Store)> OpenCompany(Host isolated, ApiTests system, Database db, int kind)
    {
        var tenant = await system.CreateTenant(kind, isolated.Password);
        var client = new ApiTests(isolated);
        client.Token(await client.Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = isolated.Password }));
        return (client, db.For(long.Parse(Id(tenant))));
    }

    [Fact]
    public async Task GlobalAndCompanyRevisionsInvalidateOnlyTheAffectedDictionaryAndParameterCaches()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var rev = scope.ServiceProvider.GetRequiredService<IDictionaryRevision>();
        await system.Login();
        var (shared, sharedStore) = await OpenCompany(isolated, system, db, 1);
        var (dedicated, dedicatedStore) = await OpenCompany(isolated, system, db, 2);
        using var sharedHttp = shared.api;
        using var dedicatedHttp = dedicated.api;
        static async Task<JsonNode> Item(ApiTests client) =>
            (await client.Call("dicts/all?codes=org_type"))["org_type"]!.AsArray().Single(x => x!["value"]!.ToString() == "301")!;
        static async Task<string> Portal(ApiTests client) => (await client.Call("auth/me"))["siteTitle"]!.ToString();
        static async Task<JsonNode> Rename(ApiTests client, string name, string owner)
        {
            var item = await Item(client);
            item["ownerScope"] = owner;
            item["label"] = name;
            return await client.Call("dict-items/" + Id(item), item, method: "PUT");
        }

        var members = new[] { (shared, sharedStore), (dedicated, dedicatedStore) };
        var key = Id(await Item(system));
        var stamps = members.Select(x => rev.Stamp(x.Item2.Owner)).ToArray();
        foreach (var (client, store) in members)
        {
            Assert.Equal(key, Id(await Item(client)));
            Assert.Equal(await Portal(system), await Portal(client));
            NoTenantMetadata(store);
        }
        var globalRev = rev.Revision;
        await Rename(system, "统一部门", "SYSTEM");
        Assert.Equal(globalRev + 1, rev.Revision);
        await system.EditSetting(ParameterSeed.SiteTitle, "统一门户");
        Assert.Equal(globalRev + 2, rev.Revision);
        foreach (var (client, store) in members)
        {
            Assert.DoesNotContain(rev.Stamp(store.Owner), stamps);
            Assert.Equal("统一部门", (await Item(client))["label"]!.ToString());
            Assert.Equal("统一门户", await Portal(client));
        }
        foreach (var (client, store) in members)
        {
            var (other, otherStore) = members.Single(x => x.Item2.Owner != store.Owner);
            string otherStamp = rev.Stamp(otherStore.Owner);
            long start = rev.Read(store.Owner);
            var row = await Rename(client, "本企业部门", "TENANT");
            CheckOverride(row, true);
            Assert.Equal(key, Id(row));
            Assert.Equal("TENANT", (await Item(client))["source"]!.ToString());
            Assert.Equal("本企业部门", (await Item(client))["label"]!.ToString());
            var parameter = await client.EditSetting(ParameterSeed.SiteTitle, "本企业门户");
            CheckOverride(parameter, true);
            Assert.Equal(start + 2, rev.Read(store.Owner));
            Assert.Equal(otherStamp, rev.Stamp(otherStore.Owner));
            Assert.Equal(globalRev + 2, rev.Revision);
            Assert.Equal("本企业门户", await Portal(client));
            Assert.Equal("统一门户", await Portal(other));
            Assert.Equal("统一部门", (await Item(other))["label"]!.ToString());
            Assert.Equal("统一部门", (await Item(system))["label"]!.ToString());
            Assert.Single(store.Rows<DictItem>().ToList());
            Assert.Single(store.Rows<Parameter>().ToList());
            Assert.Empty(store.Rows<DictType>().ToList());
            CheckOverride(await client.Call("dict-items/" + key + "/reset", method: "POST"), false);
            CheckOverride(await client.Call($"parameters/{Id(parameter)}/reset", method: "POST"), false);
            Assert.Equal("统一门户", await Portal(client));
            Assert.Equal("统一部门", (await Item(client))["label"]!.ToString());
            Assert.Equal(start + 4, rev.Read(store.Owner));
            await client.EditSetting("org.root_type", "301", 403);
            NoTenantMetadata(store);
            var previous = rev.Stamp(store.Owner);
            Assert.Throws<InvalidOperationException>(() => store.Atomic<bool>(() =>
            {
                var original = store.Effective<Parameter>(p => p.Code == ParameterSeed.SiteTitle).Single();
                original.DefaultValue = "回滚";
                store.SaveSetting(original, original.Version);
                throw new InvalidOperationException();
            }));
            Assert.Equal(previous, rev.Stamp(store.Owner));
            Assert.Equal("统一门户", await Portal(client));
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task LanguageDraftAndPublicationKeepIndependentDeltasAndInheritNewGlobalKeys()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        var (shared, sharedStore) = await OpenCompany(isolated, system, db, 1);
        var (dedicated, dedicatedStore) = await OpenCompany(isolated, system, db, 2);
        using var sharedHttp = shared.api;
        using var dedicatedHttp = dedicated.api;
        const string path = "languages/zh-CN/";
        static async Task<JsonNode> Edit(ApiTests client, Dictionary<string, string?> texts)
        {
            var version = Number(await client.Call(path + "draft"), "version");
            return await client.Call(path + "draft", new { version, texts }, method: "PUT");
        }
        static async Task Publish(ApiTests client, JsonNode draft) =>
            await client.Call(path + "publish", new { version = Number(draft, "version") });
        static async Task<JsonNode> Bundle(ApiTests client)
        {
            var active = (await client.Call("languages/active")).AsArray().Single(l => l!["code"]!.ToString() == "zh-CN")!;
            var bundle = await client.Call(path + "bundle");
            Assert.Equal(Number(active, "publishedVersion"), Number(bundle, "publishedVersion"));
            var language = (await client.Call("languages"))["items"]!.AsArray().Single(l => l!["code"]!.ToString() == "zh-CN")!;
            var detail = await client.Call("languages/" + Id(language));
            Assert.Equal(Number(bundle, "publishedVersion"), Number(language, "publishedVersion"));
            Assert.Equal(Number(bundle, "publishedVersion"), Number(detail, "publishedVersion"));
            return bundle;
        }
        var members = new[] { (shared, sharedStore), (dedicated, dedicatedStore) };
        foreach (var (client, store) in members)
        {
            var original = await Bundle(client);
            var draft = await Edit(client, new() { ["insights.public"] = "企业译文", ["oa.printHint"] = null });
            Assert.Equal("企业译文", draft["texts"]!["insights.public"]!.ToString());
            Assert.Null(draft["texts"]!["oa.printHint"]);
            Assert.True(JsonNode.DeepEquals(original["texts"], (await Bundle(client))["texts"]));
            var pack = Assert.Single(store.Rows<InterfacePack>().ToList());
            var delta = JsonNode.Parse(pack.Draft)!;
            Assert.Single(delta["changed"]!.AsObject());
            Assert.Equal("oa.printHint", Assert.Single(delta["removed"]!.AsArray())!.ToString());
            Assert.Empty(JsonNode.Parse(pack.Published)!["changed"]!.AsObject());
            Assert.Empty(store.Rows<Language>().ToList());
            await Publish(client, draft);
            Assert.Equal("企业译文", (await Bundle(client))["texts"]!["insights.public"]!.ToString());
            await Edit(client, new() { ["local.unpublished"] = "未发布" });
            Assert.Null((await Bundle(client))["texts"]!["local.unpublished"]);
            Assert.Null((await Bundle(system))["texts"]!["local.unpublished"]);
        }
        await Publish(system, await Edit(system, new() { ["insights.public"] = "全局新译文", ["new.global"] = "新词条" }));
        foreach (var (client, store) in members)
        {
            var inherited = await Bundle(client);
            Assert.Equal("新词条", inherited["texts"]!["new.global"]!.ToString());
            Assert.Equal("企业译文", inherited["texts"]!["insights.public"]!.ToString());
            Assert.Null(inherited["texts"]!["oa.printHint"]);
            var version = Number(await client.Call(path + "draft"), "version");
            var unchanged = await client.Call(path + "bundle/reset?key=new.global&version=" + version, method: "POST");
            Assert.Equal(version, Number(unchanged, "version"));
            var reset = await client.Call(path + "bundle/reset?key=insights.public&version=" + version, method: "POST");
            Assert.Equal("全局新译文", reset["texts"]!["insights.public"]!.ToString());
            Assert.Equal("未发布", reset["texts"]!["local.unpublished"]!.ToString());
            var published = await Bundle(client);
            Assert.Null(published["texts"]!["local.unpublished"]);
            Assert.Null(published["texts"]!["oa.printHint"]);
            await client.Call(path + "bundle/reset?version=" + version, status: 409, method: "POST");
            CheckOverride(await client.Call(path + "bundle/reset", method: "POST"), false);
            Assert.True(JsonNode.DeepEquals((await Bundle(system))["texts"], (await Bundle(client))["texts"]));
            Assert.Empty(store.Rows<InterfacePack>().ToList());
            var language = (await client.Call("languages"))["items"]!.AsArray().Single(l => l!["code"]!.ToString() == "en-US")!;
            language["active"] = false;
            CheckOverride(await client.Call("languages/" + Id(language), language, method: "PUT"), true);
            await client.Call("languages/en-US/bundle", status: 404);
            await system.Call("languages/en-US/bundle");
            CheckOverride(await client.Call($"languages/{Id(language)}/reset", method: "POST"), false);
            await client.Call("languages/en-US/bundle");
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task LocalBusinessTranslationsKeepGlobalIdentityAndResetIndependently()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        system.Language("en-US");
        static async Task<JsonNode> Home(ApiTests client) => Flatten(await client.Call("menus/my"))
            .Single(m => m["code"]!.ToString() == "home");
        var menu = Id(await Home(system));
        object Translation(string content) => new { entityName = "SysMenu", entityId = menu, fieldName = "title", langCode = "en-US", content };
        var global = await system.Call("lang-texts", Translation("System home"), 201);
        string path = "lang-texts/" + Id(global);
        foreach (int kind in new[] { 1, 2 })
        {
            var (client, store) = await OpenCompany(isolated, system, db, kind);
            using var companyHttp = client.api;
            client.Language("en-US");
            Assert.Equal("System home", (await Home(client))["title"]!.ToString());
            var saved = await client.Call("lang-texts", Translation("Company home"), 201);
            Assert.Equal(Id(global), Id(saved));
            CheckOverride(saved, true);
            Assert.Equal("Company home", (await Home(client))["title"]!.ToString());
            Assert.Equal("System home", (await Home(system))["title"]!.ToString());
            var detail = await client.Call(path);
            CheckOverride(detail, true);
            Assert.Single(store.Rows<LangText>().ToList());
            await client.Call(path, method: "DELETE");
            CheckOverride(await client.Call(path), false);
            Assert.Equal("System home", (await Home(client))["title"]!.ToString());
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task ResettingOneTenantDefaultRestoresTheGlobalChoiceWithoutShadowCopies()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        static async Task<JsonArray> Options(ApiTests client) =>
            (await client.Call("dicts/all?codes=org_type"))["org_type"]!.AsArray();
        static string Default(JsonArray rows, string field) =>
            Assert.Single(rows, x => x!["isDefault"]!.GetValue<bool>())![field]!.ToString();

        var first = (await Options(system)).Single(i => i!["value"]!.ToString() == "301")!;
        first["isDefault"] = true;
        await system.Call("dict-items/" + Id(first), first, method: "PUT");
        foreach (int kind in new[] { 1, 2 })
        {
            var (client, store) = await OpenCompany(isolated, system, db, kind);
            using var apiClient = client.api;
            var option = (await Options(client)).First(i => i!["value"]!.ToString() != "301")!;
            option["ownerScope"] = "TENANT";
            option["isDefault"] = true;
            await client.Call("dict-items/" + Id(option), option, method: "PUT");
            Assert.Equal(option["value"]!.ToString(), Default(await Options(client), "value"));
            Assert.Single(store.Rows<DictItem>().ToList());
            Assert.Equal("301", Default(await Options(system), "value"));
            await client.Call($"dict-items/{Id(option)}/reset", method: "POST");
            Assert.Equal("301", Default(await Options(client), "value"));

            var languages = (await client.Call("languages"))["items"]!.AsArray();
            var english = languages.Single(l => l!["code"]!.ToString() == "en-US")!;
            english["isDefault"] = true;
            await client.Call("languages/" + Id(english), english, method: "PUT");
            Assert.Equal("en-US", Default((await client.Call("languages/active")).AsArray(), "code"));
            Assert.Single(store.Rows<Language>().ToList());
            Assert.Equal("zh-CN", Default((await system.Call("languages/active")).AsArray(), "code"));

            // 到期任务从系统域派发，消息须按收件企业的生效语种和模板渲染。
            var company = db.Main.Get<Tenant>(store.Owner);
            var queue = scope.ServiceProvider.GetRequiredService<IExpiryQueue>();
            Assert.True(queue.Enqueue(store, company, new ExpiryDelivery
            {
                Id = store.Owner, Deadline = DateTime.UtcNow.AddDays(2), Days = 7, Channel = "IN_APP"
            }));
            var message = store.Rows<Notification>().Single(n => n.BusinessType == "TENANT_EXPIRY");
            Assert.Equal("Subscription expiry · " + company.Name, message.Title);
            Assert.Equal(Store.System, db.Context.Owner);

            await client.Call($"languages/{Id(english)}/reset", method: "POST");
            Assert.Equal("zh-CN", Default((await client.Call("languages/active")).AsArray(), "code"));
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task NotificationRulesFollowLiveGlobalVersionsAndResetOnlyTheSelectedCompany()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var revisions = scope.ServiceProvider.GetRequiredService<IDictionaryRevision>();
        await system.Login();
        var shared = await OpenCompany(isolated, system, db, 1);
        var dedicated = await OpenCompany(isolated, system, db, 2);
        using var sharedHttp = shared.Client.api;
        using var dedicatedHttp = dedicated.Client.api;
        const string kind = "NOTICE_RECEIPT";
        const string path = "notification-rules/" + kind;
        var members = new[] { shared, dedicated };
        await system.Call(path + "/reset", status: 403, method: "POST");
        foreach (var (client, store) in members)
        {
            var (other, otherStore) = members.Single(pair => pair.Store.Owner != store.Owner);
            var globalRevision = revisions.Revision;
            var localRevision = revisions.Read(store.Owner);
            var otherRevision = revisions.Read(otherStore.Owner);
            var original = await Rule(system, kind);
            var inherited = await Rule(client, kind);
            CheckOverride(inherited, false);
            Assert.True(JsonNode.DeepEquals(original, inherited));
            await client.Call(path + "/reset", status: 403, method: "POST");

            original["reminderIntervalMinutes"] = Number(original, "reminderIntervalMinutes") + 1;
            var updated = await system.Call(path, original, method: "PUT");
            CheckOverride(updated, false);
            Assert.Equal(globalRevision + 1, revisions.Revision);
            Assert.True(JsonNode.DeepEquals(updated, await Rule(client, kind)));
            Assert.True(JsonNode.DeepEquals(updated, await Rule(other, kind)));
            await system.Call(path, original, 409, "PUT");
            await client.Call(path, inherited, 409, "PUT");
            inherited.AsObject().Remove("version");
            await client.Call(path, inherited, 409, "PUT");
            Assert.Empty(store.Rows<NotificationRule>().ToList());

            updated["workdayStartHour"] = 8;
            updated["dailyReminderLimit"] = 6;
            var local = await client.Call(path, updated, method: "PUT");
            CheckOverride(local, true);
            Assert.Equal(localRevision + 1, revisions.Read(store.Owner));
            Assert.Equal(8, Number(local, "workdayStartHour"));
            Assert.Equal(6, Number(local, "dailyReminderLimit"));
            Assert.True(JsonNode.DeepEquals(local, await Rule(client, kind)));
            Assert.Equal(store.Owner, Assert.Single(store.Rows<NotificationRule>().ToList()).TenantId);
            await client.Call(path, updated, 409, "PUT");
            var hostRule = await Rule(system, kind);
            hostRule["dailyReminderLimit"] = Number(hostRule, "dailyReminderLimit") + 1;
            var latest = await system.Call(path, hostRule, method: "PUT");
            Assert.Equal(globalRevision + 2, revisions.Revision);
            Assert.Equal(0, Number(latest, "workdayStartHour"));
            Assert.True(JsonNode.DeepEquals(latest, await Rule(other, kind)));
            Assert.True(JsonNode.DeepEquals(local, await Rule(client, kind)));
            Assert.Equal(otherRevision, revisions.Read(otherStore.Owner));

            var reset = await client.Call(path + "/reset", method: "POST");
            CheckOverride(reset, false);
            Assert.True(JsonNode.DeepEquals(latest, reset));
            Assert.True(JsonNode.DeepEquals(latest, await Rule(client, kind)));
            Assert.Equal(localRevision + 2, revisions.Read(store.Owner));
            Assert.Equal(otherRevision, revisions.Read(otherStore.Owner));
            Assert.Equal(globalRevision + 2, revisions.Revision);
            NoTenantMetadata(store);
            NoTenantMetadata(otherStore);
        }
    }

    [Fact]
    public async Task CompanyConfigurationResetsReturnToTheLiveGlobalRowsAcrossBothDatabaseModes()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        var (shared, sharedStore) = await OpenCompany(isolated, system, db, 1);
        var (dedicated, dedicatedStore) = await OpenCompany(isolated, system, db, 2);
        using var sharedHttp = shared.api;
        using var dedicatedHttp = dedicated.api;
        const string templates = "notification-templates";
        const string policies = "open-api/settings";
        const string code = "tenant.department.create";
        const string defaults = "open-api/defaults";
        const string archive = "audit/archive-settings";
        static async Task<JsonNode> Policy(ApiTests client) =>
            (await client.Call(policies)).AsArray().Single(x => x!["code"]!.ToString() == code)!;
        static async Task<JsonNode> Template(ApiTests client) =>
            Assert.Single((await client.Call(templates + "?businessType=NOTICE_APPROVAL&channel=EMAIL&language=en-US")).AsArray())!;
        var source = (await system.Call("report-datasets?keyword=notices"))["items"]!.AsArray()
            .Single(x => x!["code"]!.ToString() == "notices")!;
        string dataset = "report-datasets/" + Id(source);
        static async Task<bool> HasNotices(ApiTests client) =>
            (await client.Call("reports/options"))["datasets"]!.AsArray().Any(x => x!["code"]!.ToString() == "notices");

        // 宿主没有企业身份。宿主清空自身授权名单，不能使所有继承同一数据集的企业失去访问权。
        await system.Call(dataset + "/grants", new { tenantIds = Array.Empty<string>() }, method: "PUT");
        Assert.False(await HasNotices(system));
        var members = new[] { (shared, sharedStore), (dedicated, dedicatedStore) };
        foreach (var (client, store) in members)
        {
            var (other, otherStore) = members.Single(x => x.Item2.Owner != store.Owner);
            var notice = await Template(client);
            notice["titleTemplate"] = "Action needed: {{title}}";
            var saved = await client.Call(templates, notice, method: "PUT");
            CheckOverride(saved, true);
            Assert.Equal(Id(notice), Id(saved));
            Assert.Single(store.Rows<NotificationTemplate>().ToList());
            Assert.Equal(notice["titleTemplate"]!.ToString(), (await Template(client))["titleTemplate"]!.ToString());
            Assert.NotEqual(notice["titleTemplate"]!.ToString(), (await Template(other))["titleTemplate"]!.ToString());
            var row = await client.Call(dataset);
            Assert.False(row["grantConfigured"]!.GetValue<bool>());
            var listed = (await client.Call("report-datasets?keyword=notices"))["items"]!.AsArray().Single(x => Id(x!) == Id(source))!;
            Assert.False(listed["grantConfigured"]!.GetValue<bool>());
            Assert.True(await HasNotices(client));
            row["name"] = "本企业的公告";
            CheckOverride(await client.Call(dataset, row, method: "PUT"), true);
            Assert.Equal("本企业的公告", (await client.Call(dataset))["name"]!.ToString());
            Assert.NotEqual("本企业的公告", (await other.Call(dataset))["name"]!.ToString());
            await client.Call(dataset + "/grants", new { tenantIds = new[] { store.Owner.ToString() } }, method: "PUT");
            Assert.Single(store.Rows<ReportDatasetGrant>().ToList());
            Assert.Single(store.Rows<ReportDataset>().ToList());

            var opt = await Policy(client);
            var maintenance = opt["maintenance"]!.GetValue<bool>();
            opt["maintenance"] = !maintenance;
            CheckOverride(await client.Call(policies + "/" + code, opt, method: "PUT"), true);
            Assert.Equal(!maintenance, (await Policy(client))["maintenance"]!.GetValue<bool>());
            Assert.Equal(maintenance, (await Policy(other))["maintenance"]!.GetValue<bool>());
            await client.Call(policies + "/system.tenant.overview", opt, 403, "PUT");
            var inherited = await client.Call(defaults);
            var limit = Number(inherited, "rateLimitPerMin");
            inherited["rateLimitPerMin"] = limit + 1;
            CheckOverride(await client.Call(defaults, inherited, method: "PUT"), true);
            Assert.Equal(limit, Number(await other.Call(defaults), "rateLimitPerMin"));
            var global = await system.Call(defaults);
            global["rateLimitPerMin"] = limit + 2;
            await system.Call(defaults, global, method: "PUT");
            Assert.Equal(limit + 1, Number(await client.Call(defaults), "rateLimitPerMin"));
            Assert.Equal(limit + 2, Number(await other.Call(defaults), "rateLimitPerMin"));
            var policy = await client.Call(archive);
            policy["runAt"] = "03:17";
            CheckOverride(await client.Call(archive, policy, method: "PUT"), true);
            Assert.Equal("03:17", (await client.Call(archive))["runAt"]!.ToString());
            Assert.NotEqual("03:17", (await other.Call(archive))["runAt"]!.ToString());
            Assert.Single(store.Rows<LogArchiveSetting>().ToList());
            Assert.Single(store.Rows<ScheduledTask>().ToList());
            Assert.Single(store.Rows<EndpointPolicy>().ToList());
            Assert.Single(store.Rows<OpenDefaults>().ToList());
            NoTenantMetadata(otherStore);

            CheckOverride(await client.Call($"{templates}/{Id(saved)}/reset", method: "POST"), false);
            var restored = await client.Call(dataset + "/reset", method: "POST");
            CheckOverride(restored, false);
            Assert.False(restored["grantConfigured"]!.GetValue<bool>());
            Assert.True(await HasNotices(client));
            Assert.False(await HasNotices(system));
            CheckOverride(await client.Call(policies + "/" + code + "/reset", method: "POST"), false);
            CheckOverride(await client.Call(defaults + "/reset", method: "POST"), false);
            CheckOverride(await client.Call(archive + "/reset", method: "POST"), false);
            Assert.Equal((await Template(system))["titleTemplate"]!.ToString(), (await Template(client))["titleTemplate"]!.ToString());
            Assert.Equal((await system.Call(dataset))["name"]!.ToString(), (await client.Call(dataset))["name"]!.ToString());
            Assert.Equal(maintenance, (await Policy(client))["maintenance"]!.GetValue<bool>());
            Assert.Equal(limit + 2, Number(await client.Call(defaults), "rateLimitPerMin"));
            Assert.Equal((await system.Call(archive))["runAt"]!.ToString(), (await client.Call(archive))["runAt"]!.ToString());
            Assert.Empty(store.Rows<ReportDatasetGrant>().ToList());
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task ApprovalIntervalResetRemovesOnlyTheLinkedTenantSchedule()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        var baseline = db.Main.Rows<ScheduledTask>().Single(t => t.Code == ScheduledTaskSeed.Approval);
        string path = $"ops/tasks/{baseline.Id}";
        foreach (int kind in new[] { 1, 2 })
        {
            var (client, store) = await OpenCompany(isolated, system, db, kind);
            using var companyHttp = client.api;
            var interval = await client.EditSetting("oa.sla_scan_ms", "31000");
            string reset = $"parameters/{Id(interval)}/reset";
            Assert.Equal("31000ms", Assert.Single(store.Rows<ScheduledTask>().ToList()).CronExpression);
            await client.Call(reset, method: "POST");
            NoTenantMetadata(store);

            await client.EditSetting("oa.sla_scan_ms", "32000");
            var schedule = Assert.Single(store.Rows<ScheduledTask>().ToList());
            await client.Call(path + "/status", new { status = 2, version = schedule.Version }, method: "PUT");
            await client.Call(reset, method: "POST");
            var paused = Assert.Single(store.Rows<ScheduledTask>().ToList());
            Assert.Equal((baseline.CronExpression, 2, null), (paused.CronExpression, paused.Status, paused.NextRunAt));
            await client.Call(path + "/reset", method: "POST");
            NoTenantMetadata(store);

            await client.EditSetting("oa.sla_scan_ms", "33000");
            CheckOverride(await client.Call(path + "/reset", method: "POST"), false);
            NoTenantMetadata(store);

            await client.EditSetting("oa.sla_scan_ms", "34000");
            schedule = Assert.Single(store.Rows<ScheduledTask>().ToList());
            await client.Call(path + "/schedule", new { cronExpression = "0 5 * * * *",
                misfirePolicy = "FIRE_ONCE", version = schedule.Version }, method: "PUT");
            await client.Call(reset, method: "POST");
            Assert.Equal("0 5 * * * *", Assert.Single(store.Rows<ScheduledTask>().ToList()).CronExpression);
            await client.Call(path + "/reset", method: "POST");
            NoTenantMetadata(store);
        }
    }

    [Fact]
    public async Task QuartzSchedulesBothCompanyModesWithoutCopyingDefinitionsOrLeakingSystemJobs()
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        await system.Login();
        var (shared, sharedStore) = await OpenCompany(isolated, system, db, 1);
        var (dedicated, dedicatedStore) = await OpenCompany(isolated, system, db, 2);
        using var sharedHttp = shared.api;
        using var dedicatedHttp = dedicated.api;
        var jobs = db.Main.Rows<ScheduledTask>().ToList();
        var systemJob = jobs.Single(t => t.Code == ScheduledTaskSeed.Expiry);
        var notice = jobs.Single(t => t.Code == ScheduledTaskSeed.Notices);
        var members = new[] { (shared, sharedStore), (dedicated, dedicatedStore) };
        string path = $"ops/tasks/{notice.Id}";
        foreach (var (client, store) in members)
        {
            Assert.Equal(new[] { "file_purge", "log_archive", "notice_publish", "oa_sla" },
                (await client.Call("ops/tasks"))["items"]!.AsArray().Select(x => x!["code"]!.ToString()).Order());
            await client.Call($"ops/tasks/{systemJob.Id}/trigger", status: 404, method: "POST");
            var schedule = await client.Call(path + "/schedule",
                new { cronExpression = "0 5 * * * *", misfirePolicy = "FIRE_ONCE", version = notice.Version }, method: "PUT");
            CheckOverride(schedule, true);
            Assert.Equal("0 5 * * * *", Assert.Single(store.Rows<ScheduledTask>().ToList()).CronExpression);
            Assert.Equal(notice.CronExpression, db.Main.Get<ScheduledTask>(notice.Id).CronExpression);
            CheckOverride(await client.Call(path + "/reset", method: "POST"), false);
            NoTenantMetadata(store);
        }
        var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 300);
        foreach (var job in jobs)
        {
            job.Status = job.Code == ScheduledTaskSeed.Notices ? 1 : 2;
            job.CronExpression = "*/10 * * * * *";
            job.NextRunAt = now.UtcDateTime;
            job.MisfirePolicy = "FIRE_ONCE";
            db.Main.Save(job, job.Version);
        }
        OperationsService At(DateTimeOffset at) => ActivatorUtilities.CreateInstance<OperationsService>(services, new Future(at));
        // 配置损坏的独立库不得打断后续租户和宿主任务。
        db.Main.Add(new Tenant { Code = "unavailable", Name = "Unavailable", TenantType = 2, Status = 1,
            ConfigId = "unavailable", Connection = "invalid-protection-payload", DbType = 2 });
        var registry = services.GetRequiredService<TaskRegistryService>();
        var scheduler = await services.GetRequiredService<Quartz.ISchedulerFactory>().GetScheduler();
        async Task Fire(DateTimeOffset at)
        {
            await registry.Reconcile(Store.System, default);
            foreach (var selected in new[] { db.Main, sharedStore, dedicatedStore })
            {
                var key = new Quartz.JobKey(notice.Code, "scheduled:" + selected.Owner);
                if (!await scheduler.CheckExists(key)) continue;
                using var context = db.Enter(selected);
                At(at).Fire(notice.Id, notice.Id, notice.Version, null, default);
            }
        }
        await Fire(now);
        await Fire(now);
        foreach (var (_, store) in members)
        {
            var run = Assert.Single(store.Rows<ScheduledTaskLog>().ToList());
            Assert.Equal((store.Owner, notice.Id, "SCHEDULED", "SUCCESS"), (run.TenantId, run.TaskId, run.TriggerType, run.Status));
            Assert.Empty(store.Rows<ScheduledTask>().ToList());
        }
        var paused = await shared.Call(path + "/status", new { status = 2, version = notice.Version }, method: "PUT");
        CheckOverride(paused, true);
        await Fire(now.AddSeconds(10));
        Assert.Single(sharedStore.Rows<ScheduledTaskLog>().ToList());
        Assert.Equal(2, dedicatedStore.Rows<ScheduledTaskLog>().Count());
        await shared.Call(path + "/reset", method: "POST");
        await Fire(now.AddSeconds(20));
        Assert.Equal(2, sharedStore.Rows<ScheduledTaskLog>().Count());
        Assert.Equal(3, dedicatedStore.Rows<ScheduledTaskLog>().Count());
        Assert.Equal(3, db.Main.Rows<ScheduledTaskLog>().Count(l => l.TaskId == notice.Id));
        Assert.All(members, pair => NoTenantMetadata(pair.Item2));
    }
}
