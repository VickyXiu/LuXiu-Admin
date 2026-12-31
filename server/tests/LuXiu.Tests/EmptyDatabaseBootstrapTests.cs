using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using SqlSugar;
using Xunit;

public partial class ApiTests
{
    private static string IconRegistry([CallerFilePath] string source = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "../../../web/src/components/icons/iconRegistry.ts"));

    private static void CheckPhysicalModels(Store store, bool main)
    {
        var db = store.Db;
        var data = new[] { typeof(Store).Assembly, typeof(ReportService).Assembly }
            .SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && t.IsDefined(typeof(SugarTable), false) &&
                (main || typeof(ITenantIdFilter).IsAssignableFrom(t)))
            .Select(db.EntityMaintenance.GetEntityInfo).ToArray();
        var tables = db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name).Order().ToArray();
        var cap = db.CurrentConnectionConfig.DbType == DbType.Sqlite
            ? new[] { "cap.Published", "cap.Received" } : ["cap.published", "cap.received"];
        Assert.Equal(data.Select(t => t.DbTableName).Concat(cap).Order(), tables);
        Assert.DoesNotContain("sys_event_outbox", tables);
        Assert.DoesNotContain("sys_schema_migration", tables);
        if (!main)
            foreach (var global in new[] { typeof(Tenant), typeof(Menu), typeof(TenantPackage), typeof(TenantFeatureGrant),
                         typeof(TenantFeatureGrantHistory), typeof(ExpiryPlan), typeof(ExpiryDelivery), typeof(InstancePulse), typeof(SystemBranding), typeof(AccountDirectory) })
                Assert.DoesNotContain(db.EntityMaintenance.GetEntityInfo(global).DbTableName, tables);
        var allIndexes = db.CurrentConnectionConfig.DbType == DbType.Sqlite
            ? db.Ado.SqlQuery<string>("SELECT name FROM sqlite_master WHERE type='index'")
            : db.Ado.SqlQuery<string>("SELECT DISTINCT index_name FROM information_schema.statistics WHERE table_schema=DATABASE()");
        foreach (var table in data)
        {
            var columns = db.DbMaintenance.GetColumnInfosByTableName(table.DbTableName, false);
            Assert.Equal(table.Columns.Where(c => !c.IsIgnore).Select(c => c.DbColumnName ?? c.PropertyName).Order(),
                columns.Select(c => c.DbColumnName).Order());
            foreach (var index in table.Type.GetCustomAttributes<SugarIndexAttribute>())
                Assert.Contains(index.IndexName, allIndexes);
        }
    }

    private static void NoTenantMetadata(Store store)
    {
        Assert.Empty(store.Rows<DictType>().ToList());
        Assert.Empty(store.Rows<DictItem>().ToList());
        Assert.Empty(store.Rows<Parameter>().ToList());
        Assert.Empty(store.Rows<Language>().ToList());
        Assert.Empty(store.Rows<InterfacePack>().ToList());
        Assert.Empty(store.Rows<LangText>().ToList());
        Assert.Empty(store.Rows<NotificationRule>().ToList());
        Assert.Empty(store.Rows<NotificationTemplate>().ToList());
        Assert.Empty(store.Rows<ReportDataset>().ToList());
        Assert.Empty(store.Rows<OpenDefaults>().ToList());
        Assert.Empty(store.Rows<EndpointPolicy>().ToList());
        Assert.Empty(store.Rows<LogArchiveSetting>().ToList());
        Assert.Empty(store.Rows<ScheduledTask>().ToList());
        Assert.Empty(store.Rows<Region>().ToList());
    }

    private async Task CheckEffectiveSettings(bool system)
    {
        var tree = Flatten(await Call("menus/my")).ToArray();
        var registry = IconRegistry();
        var routes = tree.Where(m => m["menuType"]!.ToString() == "ROUTE").ToList();
        Assert.Equal(system ? 40 : 37, routes.Count);
        foreach (var node in tree)
        {
            var icon = node["icon"]!.ToString();
            Assert.False(string.IsNullOrWhiteSpace(icon) || icon == "Document");
            Assert.Matches(@"\b" + Regex.Escape(icon) + @":\s*\w+Icon\b", registry);
            Assert.Null(node["scope"]);
            Assert.Null(node["revoked"]);
            Assert.Null(node["tenantId"]);
        }
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        var expected = JsonNode.Parse(stream)!;
        foreach (var code in new[] { "zh-CN", "en-US" })
        {
            Language(code);
            var groups = (await Call("dicts/all")).AsObject();
            Assert.Equal(80, groups.Count);
            Assert.Null(groups["menu_scope"]);
            foreach (var item in Dictionaries.Groups)
            {
                var values = groups[item.Code]!.AsArray();
                Assert.Equal(item.Options.Select(x => x.Value), values.Select(x => x!["value"]!.ToString()));
                Assert.Equal(item.Options.Select(x => code == "en-US" ? x.English : x.Label), values.Select(x => x!["label"]!.ToString()));
            }
            var bundle = (await Call("languages/" + code + "/bundle"))["texts"]!.AsObject();
            Assert.Equal(3221, bundle.Count);
            Assert.Equal(code == "zh-CN" ? "仅当前租户可用" : "Current tenant only", bundle["insights.public"]!.ToString());
            Assert.True(JsonNode.DeepEquals(expected[code], bundle));
            var sources = (await Call("report-datasets/source-options")).AsArray();
            AssertReportSourceFields(sources, code == "en-US");
            foreach (var source in sources)
            {
                var labels = source!["fields"]!.AsArray().Select(f => f!["label"]!.ToString()).ToList();
                Assert.Equal(labels.Count, labels.Distinct().Count());
                Assert.DoesNotContain("组织 ID", labels);
                Assert.DoesNotContain("Organization ID", labels);
            }
        }
        var datasets = (await Call("report-datasets"))["items"]!.AsArray();
        Assert.Equal(4, datasets.Count);
        foreach (var dataset in datasets)
        {
            var source = dataset!["sourceType"]!.ToString();
            var keys = JsonNode.Parse(dataset["columnsJson"]!.ToString())!.AsArray().Select(k => k!.ToString()).ToArray();
            Assert.NotEmpty(keys);
            Assert.DoesNotContain("id", keys);
            Assert.Equal(ReportFields.Keys(source).Where(k => k == "orgId" || k != "id" && !k.EndsWith("Id", StringComparison.Ordinal)), keys);
        }
        Assert.Equal(102, Number(await Call("parameters"), "total"));
        CheckSeedRules((await Call("notification-rules")).AsArray());
        Assert.Equal(20, (await Call("notification-templates")).AsArray().Count);
        Assert.Equal(system ? 72 : 61, (await Call("open-api/settings")).AsArray().Count);
        Assert.NotNull(await Call("open-api/defaults"));
        Assert.Equal(system ? 9 : 4, Number(await Call("ops/tasks"), "total"));
        Assert.NotNull(await Call("audit/archive-settings"));
        Assert.Empty((await Call("regions")).AsArray());
    }

    [Fact]
    public async Task EmptyDatabaseBootstrapsOnceAndNewCompaniesUseGlobalBaselinesWithoutCopies()
    {
        using var isolated = new Host { CreateMainOnStartup = true };
        Assert.False(Directory.Exists(isolated.Root));
        var system = new ApiTests(isolated);
        using var http = system.api;
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var main = db.Main;
        var assemblies = new[] { typeof(Store).Assembly, typeof(ReportService).Assembly };
        var seeds = services.GetServices<IModuleSeed>().Where(s => assemblies.Contains(s.GetType().Assembly)).ToArray();
        var expected = assemblies.SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && typeof(IModuleSeed).IsAssignableFrom(t))
            .OrderBy(t => t.GetCustomAttribute<SeedOrderAttribute>()!.Order).ThenBy(t => t.FullName, StringComparer.Ordinal);
        Assert.Equal(expected, seeds.Select(s => s.GetType()));
        Assert.Same(Assert.Single(seeds.OfType<NotificationSeed>()),
            services.GetRequiredService<ISqlSugarEntitySeedData<NotificationRule>>());
        Assert.Same(Assert.Single(seeds.OfType<NotificationTemplateSeed>()),
            services.GetRequiredService<ISqlSugarEntitySeedData<NotificationTemplate>>());
        Assert.Same(Assert.Single(seeds.OfType<ReportDatasetSeed>()),
            services.GetRequiredService<ISqlSugarEntitySeedData<ReportDataset>>());
        CheckPhysicalModels(main, true);
        Assert.Empty(main.Rows<Tenant>().ToList());
        await system.AssertNoPublicTenants();
        var brand = (await system.Call("auth/tenant-branding")).AsObject();
        Assert.False(brand.ContainsKey("tenants"));
        Assert.False(brand.ContainsKey("allowTenantSelect"));
        var directory = Assert.Single(main.Rows<AccountDirectory>().ToList());
        Assert.Equal(Store.System, directory.TenantId);
        Assert.Equal(SystemBranding.AdministratorId, directory.UserId);
        Assert.Equal(isolated.SuperAccount.ToLowerInvariant(), directory.Account);
        await system.Login();
        Assert.Equal(0, Number(await system.Call("tenants"), "total"));
        var me = await system.Call("auth/me");
        Assert.True(me["isSuperAdmin"]!.GetValue<bool>());
        Assert.Equal("0", me["tenantId"]!.ToString());
        Assert.Null(me["actingTenant"]);
        Assert.Null(me["tenant"]!["isPlatform"]);
        Assert.Equal(999, Number(me, "accountType"));
        Assert.Equal(0, Assert.Single(main.Rows<User>().ToList()).TenantId);
        Assert.Equal(10, main.Rows<Menu>().Count(m => m.MenuType == "GROUP"));
        Assert.Equal(2, main.Rows<InterfacePack>().Count());
        Assert.Equal(0, main.Rows<Region>().Count());
        var parameters = main.Rows<Parameter>().ToList().ToDictionary(p => p.Code);
        Assert.Equal("ARITHMETIC", parameters["captcha.mode"].DefaultValue);
        Assert.Equal("0", parameters["auth.session_limit"].DefaultValue);
        Assert.Equal("", parameters["region.amap_key"].DefaultValue);
        Assert.All(parameters.Values, row => Assert.Equal(SeedId.For<Parameter>(row.Code), row.Id));
        Assert.All(main.Rows<DictType>().ToList(), row => Assert.Equal(SeedId.For<DictType>(row.Code), row.Id));
        var rules = main.Rows<NotificationRule>().ToList();
        Assert.Equal(5, rules.Count);
        Assert.All(rules, rule =>
        {
            Assert.Equal(Store.System, rule.TenantId);
            Assert.Equal(SeedId.For<NotificationRule>(rule.BusinessType), rule.Id);
            Assert.Equal("", rule.EncryptedWebhook);
        });
        var local = Assert.Single(main.Rows<StorageConfig>().ToList());
        Assert.True(local.IsDefault);
        Assert.Equal(SeedId.For<StorageConfig>(local.Code), local.Id);
        Assert.Equal(SeedId.For<Organization>("system"), Assert.Single(main.Rows<Organization>().ToList()).Id);
        Assert.All(main.Rows<NotificationTemplate>().ToList(), row =>
            Assert.Equal(SeedId.For<NotificationTemplate>($"{row.BusinessType}:{row.Channel}:{row.Language}"), row.Id));
        Assert.All(main.Rows<ReportDataset>().ToList(), row => Assert.Equal(SeedId.For<ReportDataset>(row.Code), row.Id));
        await system.CheckEffectiveSettings(true);

        List<Store> stores = [main];
        foreach (var kind in new[] { 1, 2 })
        {
            var created = await system.CreateTenant(kind, isolated.Password);
            var id = long.Parse(Id(created));
            var tenant = main.Get<Tenant>(id);
            var store = db.For(tenant);
            stores.Add(store);
            if (kind == 2)
            {
                Assert.Equal("******", created["connection"]!.ToString());
                Assert.NotEmpty(tenant.Connection);
                Assert.DoesNotContain(tenant.ConfigId, tenant.Connection);
                CheckPhysicalModels(store, false);
            }
            NoTenantMetadata(store);
            var root = Assert.Single(store.Rows<Organization>().ToList());
            var owner = Assert.Single(store.Rows<User>().ToList());
            Assert.Equal(root.Id, owner.OrgId);
            Assert.Equal(888, owner.AccountType);
            Assert.Equal(id, owner.TenantId);
            var route = Assert.Single(main.Rows<AccountDirectory>().Where(x => x.TenantId == id).ToList());
            Assert.Equal(owner.Id, route.UserId);
            Assert.Equal(owner.Account.ToLowerInvariant(), route.Account);
            Assert.False(owner.TotpEnabled);
            Assert.Null(owner.EncryptedTotpSecret);
            Assert.Null(owner.TotpLastStep);
            var storage = Assert.Single(store.Rows<StorageConfig>().ToList());
            Assert.Equal("LOCAL", storage.Provider);
            Assert.True(storage.IsDefault);
            var files = services.GetRequiredService<LocalFileService>();
            var key = $"{id}/{Guid.NewGuid():N}";
            Assert.StartsWith(Path.Combine(isolated.Root, "files", id.ToString()), files.Resolve(id, key));
            Assert.Throws<Fault>(() => files.Resolve(Store.System, key));

            var client = new ApiTests(isolated);
            using var requester = client.api;
            client.Token(await client.Call("auth/login", new { tenantCode = tenant.Code, account = "owner", password = isolated.Password }));
            var identity = await client.Call("auth/me");
            Assert.Equal(id.ToString(), identity["tenantId"]!.ToString());
            Assert.False(identity["isSuperAdmin"]!.GetValue<bool>());
            Assert.Equal(owner.Id.ToString(), identity["userId"]!.ToString());
            await client.CheckEffectiveSettings(false);
            NoTenantMetadata(store);
        }
        Assert.Equal(2, main.Rows<Tenant>().Count());
        Assert.Equal(2, main.Rows<TenantFeatureGrant>().Count());
        // 从只缺路由主表的存量数据恢复，再次启动不得重写已一致记录。
        Assert.Equal(3, main.Db.Deleteable<AccountDirectory>().Where(x => x.TenantId >= 0).ExecuteCommand());
        services.GetRequiredService<Bootstrap>().Initialize();
        Assert.Equal(stores.Select(s => s.Owner).Order(), main.Rows<AccountDirectory>().ToList().Select(x => x.TenantId).Order());
        var writes = new List<string>();
        foreach (var store in stores)
            store.Db.Aop.OnLogExecuting = (sql, _) =>
            {
                if (Regex.IsMatch(sql, @"(?i)^\s*(insert|delete|update|alter|drop|create|replace|truncate)\b")) writes.Add(sql);
            };
        var revisions = services.GetRequiredService<IDictionaryRevision>();
        var stamps = stores.Select(s => revisions.Stamp(s.Owner)).ToList();
        var bootstrap = services.GetRequiredService<Bootstrap>();
        bootstrap.Initialize();
        Assert.Empty(writes);
        Assert.Equal(stamps, stores.Select(s => revisions.Stamp(s.Owner)));

        // 模拟已有企业和模板、但主库尚无规则的部署。启动只补缺失的五条全局规则。
        Assert.Equal(5, main.Db.Deleteable<NotificationRule>().Where(r => r.TenantId == Store.System).ExecuteCommand());
        writes.Clear();
        bootstrap.Initialize();
        Assert.NotEmpty(writes);
        Assert.All(writes, sql =>
        {
            Assert.StartsWith("INSERT", sql.TrimStart(), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("sys_notification_rule", sql, StringComparison.OrdinalIgnoreCase);
        });
        CheckSeedRules((await system.Call("notification-rules")).AsArray());
        foreach (var store in stores)
        {
            var effective = store.Effective<NotificationRule>();
            Assert.Equal(5, effective.Count);
            Assert.All(effective, row => Assert.Equal(SeedId.For<NotificationRule>(row.BusinessType), row.Id));
        }
        stamps = stores.Select(s => revisions.Stamp(s.Owner)).ToList();
        writes.Clear();
        bootstrap.Initialize();
        Assert.Empty(writes);
        Assert.Equal(stamps, stores.Select(s => revisions.Stamp(s.Owner)));
        foreach (var store in stores.Skip(1)) NoTenantMetadata(store);
    }
}
