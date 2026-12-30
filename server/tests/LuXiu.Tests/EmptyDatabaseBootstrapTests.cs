using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

public partial class ApiTests
{
    // 在生产迁移计划接管物理库前记录表清单，平台与独立库各应从零表起步。
    private sealed class EmptySchemaProbe : ISchemaPlan
    {
        private readonly ApplicationSchema plan = new();
        public IReadOnlyList<Type> MainTables => plan.MainTables;
        public IEnumerable<Type> ExpectedTables(bool main) => plan.ExpectedTables(main);
        public Dictionary<long, string[]> Before { get; } = [];

        public SchemaMigrationRunner For(Store store)
        {
            if (!Before.ContainsKey(store.Owner))
                Before.Add(store.Owner, store.Db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name).ToArray());
            return plan.For(store);
        }
    }

    [Fact]
    public async Task EmptyDatabaseBootstrapsPlatformAndBothTenantKindsWithoutRestartWrites()
    {
        // 旧库测试可能已在同一进程加载过历史包。独立运行本用例时，整个新库链路都不能触发其惰性读取。
        var prior = typeof(LanguageSeed).Assembly.GetType("LuXiu.Core.InterfacePackSeed", true)!
            .GetField("Previous", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        bool HistoryLoaded() => (bool)prior.GetType().GetProperty(nameof(Lazy<object>.IsValueCreated))!.GetValue(prior)!;
        var loadedBefore = HistoryLoaded();
        var schema = new EmptySchemaProbe();
        var renderer = new RecordingRenderer();
        using var isolated = new Host
        {
            UseDefaultCaptcha = true,
            TestServices = services =>
            {
                services.AddSingleton<ISchemaPlan>(schema);
                services.AddSingleton<ICaptchaRenderer>(renderer);
            }
        };
        Assert.False(Directory.Exists(isolated.Root));
        // 创建真实 Testing 宿主触发 Program 中的 Bootstrap.Initialize()，不预建表或写入测试种子。
        var platform = new ApiTests(isolated);
        using var http = platform.api;
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var registry = RegisteredMenuIcons();
        var seed = InterfaceSeed();
        var stores = new List<Store> { db.Main };
        var routes = db.Main.Rows<Menu>().Where(m => m.BuiltIn && m.MenuType == "ROUTE").ToList();
        Assert.Equal(40, routes.Count);

        async Task Verify(ApiTests client, Store store)
        {
            var tenant = db.Main.Get<Tenant>(store.Owner);
            var main = tenant.Id == Store.Platform;
            var admin = store.Get<User>(tenant.AdminUserId);
            Assert.Equal(main ? 999 : 888, admin.AccountType);
            Assert.Equal(main ? isolated.PlatformAccount : "owner", admin.Account);
            Assert.Equal(tenant.Code, store.Get<Organization>(admin.OrgId).Code);
            var challenge = await client.Call("auth/captcha?tenantCode=" + tenant.Code);
            Assert.Equal("ARITHMETIC", challenge["mode"]!.ToString());
            client.Token(await client.Call("auth/login", new
            {
                account = admin.Account, password = isolated.Password, tenantId = tenant.Id.ToString(),
                captchaId = challenge["captchaId"]!.ToString(), captchaCode = SingleDigitResult(renderer.LastCode).ToString()
            }));
            Assert.Equal(tenant.Id.ToString(), Id((await client.Call("auth/me"))["tenant"]!));
            var menu = Flatten(await client.Call("menus/my")).Where(m => m["menuType"]!.ToString() == "ROUTE")
                .ToDictionary(m => m["code"]!.ToString(), m => m["icon"]!.ToString());
            Assert.Equal(main ? 40 : 38, menu.Count);
            foreach (var route in routes.Where(m => main || m.Scope == "COMMON"))
            {
                Assert.Equal(route.Icon, menu[route.Code]);
                Assert.NotEqual("Document", route.Icon);
                Assert.Contains(route.Icon, registry);
            }
            var home = store.Rows<Menu>().Single(m => m.Code == "home");
            Assert.True(home.AffixTab && home.KeepAlive);
            AssertSeededSettings(store, db.Main);
            foreach (var language in new[] { "zh-CN", "en-US" })
            {
                client.Language(language);
                await client.AssertFreshTranslations(store, language, seed[language]!.AsObject());
                await client.AssertFreshReportCatalog(language == "en-US");
            }
        }

        AssertFreshSchema(db.Main, schema);
        await Verify(platform, db.Main);
        foreach (var kind in new[] { 1, 2 })
        {
            var id = Id(await platform.CreateTenant(kind, isolated.Password));
            var store = db.For(db.Main.Get<Tenant>(long.Parse(id)));
            stores.Add(store);
            if (kind == 2) AssertFreshSchema(store, schema);
            var member = new ApiTests(isolated);
            using var memberHttp = member.api;
            await Verify(member, store);
        }
        Assert.Equal(2, schema.Before.Count);
        AssertNoBootstrapWrites(services, stores.ToArray());
        Assert.Equal(loadedBefore, HistoryLoaded());
    }

    private static void AssertFreshSchema(Store store, EmptySchemaProbe schema)
    {
        Assert.Empty(schema.Before[store.Owner]);
        var main = store.Owner == Store.Platform;
        var history = store.Rows<SchemaMigration>().ToList();
        Assert.Equal(main ? 28 : 20, history.Count);
        Assert.All(history, h => Assert.Equal(main ? "MAIN" : "TENANT", h.Scope));
        Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store, apply: false));
        var models = schema.ExpectedTables(main).Select(t => store.Db.EntityMaintenance.GetEntityInfo(t)).ToList();
        var actual = store.Db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name);
        Assert.Equal(models.Select(m => m.DbTableName).Order(), actual.Order());
        foreach (var model in models)
        {
            var columns = store.Db.DbMaintenance.GetColumnInfosByTableName(model.DbTableName, false)
                .Select(c => c.DbColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var col in model.Columns.Where(c => !c.IsIgnore))
                Assert.Contains(col.DbColumnName ?? col.PropertyName, columns);
        }
    }

    private static HashSet<string> RegisteredMenuIcons([CallerFilePath] string file = "")
    {
        var path = Path.Combine(Path.GetDirectoryName(file)!, "../../../web/src/modules/menu/iconRegistry.ts");
        var map = Regex.Match(File.ReadAllText(path), @"(?s)\bconst\s+icons\s*:[^=]*=\s*\{(.*?)\}");
        Assert.True(map.Success, path);
        return map.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split(':')[0].Trim()).ToHashSet(StringComparer.Ordinal);
    }

    private async Task AssertFreshTranslations(Store store, string language, JsonObject latest)
    {
        bool english = language == "en-US";
        var catalog = (await Call("dicts/all")).AsObject();
        Assert.Equal(BuiltInDictionaryCount, catalog.Count);
        var groups = new Dictionaries().HasData().ToArray();
        Assert.Equal(groups.Select(g => g.Code).Order(), catalog.Select(p => p.Key).Order());
        foreach (var group in groups)
        {
            var items = catalog[group.Code]!.AsArray();
            Assert.Equal(group.Options.Select(o => o.Value), items.Select(i => i!["value"]!.ToString()));
            Assert.Equal(group.Options.Select(o => english ? o.English : o.Label), items.Select(i => i!["label"]!.ToString()));
            Assert.All(items, item => Assert.False(string.IsNullOrWhiteSpace(item!["label"]!.ToString())));
        }
        var bundle = await Call($"languages/{language}/bundle?tenantId={store.Owner}");
        Assert.Equal(1, Number(bundle, "publishedVersion"));
        var texts = bundle["texts"]!.AsObject();
        Assert.Equal(3209, texts.Count);
        Assert.Equal(english ? "Current tenant only" : "仅当前租户可用", texts["insights.public"]!.ToString());
        Assert.True(JsonNode.DeepEquals(latest, texts));
        var pack = PackFor(store, language);
        Assert.Equal(pack.SeedSnapshot, pack.Published);
        Assert.Equal(pack.Published, pack.Draft);
        Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(pack.SeedSnapshot!)));
    }

    private async Task AssertFreshReportCatalog(bool english)
    {
        var sources = (await Call("report-datasets/source-options")).AsArray();
        AssertReportSourceFields(sources, english);
        var catalog = await Call("report-datasets?pageSize=100");
        Assert.Equal(4, Number(catalog, "total"));
        var rows = catalog["items"]!.AsArray().ToDictionary(d => d!["code"]!.ToString());
        Assert.Equal(4, sources.Count);
        foreach (var source in sources)
        {
            var code = source!["value"]!.ToString();
            var fields = source["fields"]!.AsArray().ToDictionary(f => f!["key"]!.ToString(), f => f!["label"]!.ToString());
            Assert.Equal(fields.Count, fields.Values.Distinct().Count());
            Assert.Equal(english ? "Organization" : "所属组织", fields["orgId"]);
            if (code != ReportDatasetSeed.Staff)
                Assert.Equal(english ? "Organization name (text)" : "组织名称（文本）", fields["department"]);
            var row = rows[code]!;
            Assert.True(row["builtIn"]!.GetValue<bool>());
            Assert.Equal(code, row["sourceType"]!.ToString());
            var columns = JsonSerializer.Deserialize<string[]>(row["columnsJson"]!.ToString())!;
            Assert.DoesNotContain("id", columns);
            Assert.Equal(fields.Keys.Where(key => key == "orgId" || key != "id" && !key.EndsWith("Id", StringComparison.Ordinal)), columns);
        }
    }

    private static void AssertSeededSettings(Store store, Store platformStore)
    {
        var main = store.Owner == Store.Platform;
        var parameters = store.Rows<Parameter>().ToList().ToDictionary(p => p.Code);
        Assert.Equal(102, parameters.Count);
        Assert.All(parameters.Values, p => Assert.True(p.BuiltIn));
        Assert.Equal("ARITHMETIC", parameters["captcha.mode"].DefaultValue);
        Assert.Equal("0", parameters["auth.session_limit"].DefaultValue);
        Assert.Equal("", parameters["region.amap_key"].DefaultValue);
        Assert.True(parameters["region.amap_key"].IsSecret);
        Assert.False(store.Rows<Region>().Any());
        if (!main)
        {
            foreach (var row in platformStore.Rows<Parameter>().ToList())
            {
                var value = row.IsSecret || row.Code is "mail.capture_folder" or "web.public_origin" or "notification.allowed_webhook_origins"
                    ? "" : row.Code == "mail.mode" ? "CAPTURE" : row.DefaultValue;
                Assert.True(parameters[row.Code].DefaultValue == value, row.Code);
            }
        }

        var templates = store.Rows<NotificationTemplate>().ToList().ToDictionary(t => (t.BusinessType, t.Channel, t.Language));
        Assert.Equal(20, templates.Count);
        Assert.False(store.Rows<NotificationRule>().Any());
        foreach (var kind in NotificationPolicy.Types)
        foreach (var channel in new[] { "INBOX", "EMAIL" })
        foreach (var lang in new[] { "zh-CN", "en-US" })
        {
            var template = templates[(kind, channel, lang)];
            var expected = NotificationText.View(kind, channel, lang, null);
            Assert.True(template.Enabled);
            Assert.Equal(expected.TitleTemplate, template.TitleTemplate);
            Assert.Equal(expected.BodyTemplate, template.BodyTemplate);
        }

        var policies = store.Rows<EndpointPolicy>().ToList();
        Assert.Equal(main ? 72 : 61, policies.Count);
        Assert.Equal(OpenCatalog.All.Where(e => main || e.Realm == "TENANT").Select(e => e.Code).Order(),
            policies.Select(p => p.Code).Order());
        Assert.All(policies, p =>
        {
            Assert.Equal("SUMMARY", p.RecordMode);
            Assert.Equal(p.Code is "orgs.read" or "users.read" or "notices.write", p.Enabled);
        });
        var defaults = Assert.Single(store.Rows<OpenDefaults>().ToList());
        Assert.Equal((300, 90, 1440, 3, 100), (defaults.RateLimitPerMin, defaults.KeyLifetimeDays,
            defaults.IdempotencyMinutes, defaults.RetryLimit, defaults.BatchLimit));

        string[] common = [ScheduledTaskSeed.Approval, ScheduledTaskSeed.Notices, ScheduledTaskSeed.Purge,
            ScheduledTaskSeed.Archive, ScheduledTaskSeed.Mail, ScheduledTaskSeed.Revoke];
        string[] platform = [ScheduledTaskSeed.Expiry, ScheduledTaskSeed.Replay, ScheduledTaskSeed.Presence];
        var tasks = store.Rows<ScheduledTask>().ToList();
        Assert.Equal((main ? common.Concat(platform) : common).Order(), tasks.Select(t => t.Code).Order());
        Assert.All(tasks, task =>
        {
            Assert.Equal(1, task.Status);
            Assert.NotNull(task.NextRunAt);
            Assert.False(string.IsNullOrWhiteSpace(task.CronExpression));
            Assert.False(string.IsNullOrWhiteSpace(task.MisfirePolicy));
        });
        var archive = Assert.Single(store.Rows<LogArchiveSetting>().ToList());
        Assert.True(archive.AutoArchiveEnabled);
        Assert.True(archive.AuditEnabled);
        Assert.True(archive.RuntimeEnabled);
        Assert.True(archive.OpenApiEnabled);
        Assert.True(archive.TaskEnabled);
        Assert.Equal("00:00", archive.RunAt);
        Assert.Equal(90, archive.AuditRetentionDays);
        Assert.Equal(30, archive.RuntimeRetentionDays);
        Assert.Equal(90, archive.OpenApiRetentionDays);
        Assert.Equal(30, archive.TaskRetentionDays);
        var storage = Assert.Single(store.Rows<StorageConfig>().ToList());
        Assert.Equal(("local-default", "LOCAL", 1, true), (storage.Code, storage.Provider, storage.Status, storage.IsDefault));
    }

    [Fact]
    public async Task DatasetSeedRepairsOnlyOriginalColumnsInExistingStores()
    {
        using var isolated = new Host();
        var admin = new ApiTests(isolated);
        using var http = admin.api;
        await admin.Login();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var shared = db.For(db.Main.Get<Tenant>(long.Parse(Id(await admin.CreateTenant(1)))));
        var separate = db.For(db.Main.Get<Tenant>(long.Parse(Id(await admin.CreateTenant(2)))));
        var stores = new[] { db.Main, shared, separate };
        const string custom = """["title","priority"]""";
        var old = JsonSerializer.Serialize(ReportFields.Keys("organization"));
        foreach (var store in stores)
        {
            foreach (var row in store.Rows<ReportDataset>().ToList())
            {
                if (row.Code == "notices") row.ColumnsJson = custom;
                else if (row.Code == "files" && store == separate) row.IsDeleted = true;
                else row.ColumnsJson = JsonSerializer.Serialize(ReportFields.Keys(row.Code));
                if (row.Code == "files" && store == db.Main) row.GrantConfigured = true;
                if (row.Code == "files" && store == shared) row.BuiltIn = false;
                store.Save(row, row.Version);
            }
            store.Add(new ReportDataset { Code = "custom", SourceType = "organization", Name = "自定义", ColumnsJson = old, Status = 1 });
        }

        // 在平台升级前开户也只复制有权使用的数据集，且修正副本时不改动平台原件。
        var copied = db.For(db.Main.Get<Tenant>(long.Parse(Id(await admin.CreateTenant(1)))));
        var snapshot = copied.Rows<ReportDataset>().ToList().ToDictionary(d => d.Code);
        Assert.DoesNotContain("files", snapshot.Keys);
        Assert.Equal(custom, snapshot["notices"].ColumnsJson);
        Assert.Equal(old, snapshot["custom"].ColumnsJson);
        Assert.DoesNotContain("id", JsonSerializer.Deserialize<string[]>(snapshot["organization"].ColumnsJson)!);
        Assert.Equal(old, db.Main.Rows<ReportDataset>().Single(d => d.Code == "organization").ColumnsJson);
        var bootstrap = services.GetRequiredService<Bootstrap>();
        bootstrap.Initialize();
        foreach (var store in stores.Append(copied))
        {
            var rows = store.Rows<ReportDataset>().ToList().ToDictionary(d => d.Code);
            var hasFiles = store == db.Main || store == shared;
            Assert.Equal(hasFiles ? 5 : 4, rows.Count);
            Assert.Equal(hasFiles, rows.ContainsKey("files"));
            if (store == db.Main) Assert.True(rows["files"].GrantConfigured);
            if (store == shared) Assert.Equal(JsonSerializer.Serialize(ReportFields.Keys("files")), rows["files"].ColumnsJson);
            Assert.Equal(custom, rows["notices"].ColumnsJson);
            Assert.Equal(old, rows["custom"].ColumnsJson);
            foreach (var row in rows.Values.Where(r => r.BuiltIn && r.Code != "notices"))
                Assert.Equal(ReportFields.Keys(row.Code).Where(k => k != "id"), JsonSerializer.Deserialize<string[]>(row.ColumnsJson));
        }
        AssertNoBootstrapWrites(services, [.. stores, copied]);
    }

    private static void AssertNoBootstrapWrites(IServiceProvider services, Store[] stores)
    {
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var versions = stores.Select(s => revision.Read(s.Owner)).ToArray();
        var writes = new List<string>();
        var queried = new HashSet<long>();
        foreach (var store in stores)
            store.Db.Aop.OnLogExecuting = (sql, _) =>
            {
                queried.Add(store.Owner);
                if (Regex.IsMatch(sql, @"^\s*(INSERT|UPDATE|DELETE|REPLACE|CREATE|ALTER|DROP|TRUNCATE)\b", RegexOptions.IgnoreCase))
                    writes.Add($"{store.Owner} {sql}");
            };
        services.GetRequiredService<Bootstrap>().Initialize();
        Assert.Equal(stores.Select(s => s.Owner).Order(), queried.Order());
        Assert.Empty(writes);
        Assert.Equal(versions, stores.Select(s => revision.Read(s.Owner)));
    }
}
