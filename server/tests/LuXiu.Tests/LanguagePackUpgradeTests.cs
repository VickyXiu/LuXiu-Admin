using LuXiu.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

public partial class ApiTests
{
    private static JsonObject InterfaceSeed()
    {
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        return JsonNode.Parse(stream)!.AsObject();
    }

    private static InterfacePack PackFor(Store store, string code)
    {
        var language = store.Rows<Language>().Single(l => l.Code == code);
        return store.Rows<InterfacePack>().Single(p => p.LanguageId == language.Id);
    }

    private static JsonObject OldInterfacePack(string code, JsonNode latest)
    {
        Assert.Equal(3209, latest.AsObject().Count);
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfacePackUpgrade20261229.json")!;
        var release = JsonNode.Parse(stream)!;
        var old = release["PreviousValues"]![code]!;
        var texts = new JsonObject();
        foreach (var item in release["Keys"]!.AsArray())
        {
            var key = item!.GetValue<string>();
            texts.Add(key, (old[key] ?? latest[key])!.DeepClone());
        }
        Assert.Equal(2710, texts.Count);
        Assert.Equal(code == "zh-CN" ? "全部租户可用" : "All tenants", texts["insights.public"]!.ToString());
        Assert.Equal(code == "zh-CN" ? "数据列 JSON" : "Column definitions (JSON)", texts["insights.columnsJson"]!.ToString());
        Assert.Equal(code == "zh-CN" ? "报表配置 JSON" : "Report configuration (JSON)", texts["insights.configJson"]!.ToString());
        Assert.Null(texts["oa.printHint"]);
        Assert.Equal(504, latest.AsObject().Count(p => !texts.ContainsKey(p.Key)));
        Assert.Equal(5, texts.Count(p => latest[p.Key] == null));
        Assert.Equal(11, texts.Count(p => latest[p.Key] != null && !JsonNode.DeepEquals(p.Value, latest[p.Key])));
        return texts;
    }

    [Fact]
    public async Task StartupUpgradesBuiltInLanguagePacksOnceAcrossPlatformAndBothTenantStores()
    {
        using var isolated = new Host();
        var admin = new ApiTests(isolated);
        using var adminHttp = admin.api;
        await admin.Login();
        var reader = new ApiTests(isolated);
        using var readerHttp = reader.api;
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var shared = db.For(db.Main.Get<Tenant>(long.Parse(Id(await admin.CreateTenant(1)))));
        var separate = db.For(db.Main.Get<Tenant>(long.Parse(Id(await admin.CreateTenant(2)))));
        var stores = new[] { db.Main, shared, separate };
        var seed = InterfaceSeed();
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var before = stores.ToDictionary(s => s.Owner, s => revision.Read(s.Owner));
        async Task CheckBundles(Store store, int version)
        {
            var active = (await reader.Call($"languages/active?tenantId={store.Owner}")).AsArray();
            foreach (var (code, latest) in seed)
            {
                var lang = active.Single(l => l!["code"]!.ToString() == code)!;
                Assert.Equal(version, Number(lang, "publishedVersion"));
                var bundle = await reader.Call($"languages/{code}/bundle?tenantId={store.Owner}");
                Assert.Equal(version, Number(bundle, "publishedVersion"));
                var texts = bundle["texts"]!.AsObject();
                Assert.Equal(3209, texts.Count);
                Assert.False(texts.ContainsKey("insights.columnsJson"));
                Assert.False(texts.ContainsKey("insights.configJson"));
                Assert.NotNull(texts["reports.countHint"]);
                Assert.NotNull(texts["oa.noDictionaryField"]);
                Assert.Equal(latest!["insights.public"]!.ToString(), texts["insights.public"]!.ToString());
                Assert.Equal(latest["oa.printHint"]!.ToString(), texts["oa.printHint"]!.ToString());
                Assert.True(JsonNode.DeepEquals(latest, texts));
                var pack = PackFor(store, code);
                Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(pack.Draft)));
                Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(pack.SeedSnapshot!)));
            }
        }
        foreach (var store in stores)
        {
            await CheckBundles(store, 1);
            foreach (var (code, latest) in seed)
            {
                var pack = PackFor(store, code);
                pack.Draft = pack.Published = OldInterfacePack(code, latest!).ToJsonString();
                pack.SeedSnapshot = null;
                store.Save(pack, pack.Version);
            }
        }
        var cfg = services.GetRequiredService<IConfiguration>();
        const string seedKey = "Database:Initialization:InitializeSeedData";
        var enabled = cfg[seedKey];
        try
        {
            cfg[seedKey] = "false";
            bootstrap.Initialize();
            foreach (var store in stores)
            {
                Assert.Equal(before[store.Owner], revision.Read(store.Owner));
                foreach (var (code, _) in seed)
                {
                    Assert.Null(PackFor(store, code).SeedSnapshot);
                    var old = await reader.Call($"languages/{code}/bundle?tenantId={store.Owner}");
                    Assert.Equal(1, Number(old, "publishedVersion"));
                    Assert.Equal(2710, old["texts"]!.AsObject().Count);
                }
            }
        }
        finally { cfg[seedKey] = enabled; }

        // 两个物理库均回到无基准列的旧表结构，共享库企业与平台共用主库迁移。
        foreach (var physical in new[] { db.Main, separate })
        {
            ResetMigrationsFrom(physical, "20261229_002");
            physical.Db.Ado.ExecuteCommand("ALTER TABLE sys_interface_pack DROP COLUMN seed_snapshot");
        }
        bootstrap.Initialize();
        foreach (var store in stores)
        {
            await CheckBundles(store, 2);
            Assert.Equal(before[store.Owner] + 1, revision.Read(store.Owner));
        }
        var writes = new List<string>();
        foreach (var store in stores)
            store.Db.Aop.OnLogExecuting = (sql, _) =>
            {
                if (Regex.IsMatch(sql, @"^\s*(INSERT|UPDATE|DELETE)\b", RegexOptions.IgnoreCase) &&
                    Regex.IsMatch(sql, @"\b(sys_interface_pack|sys_lang)\b", RegexOptions.IgnoreCase)) writes.Add(sql);
            };
        bootstrap.Initialize();
        Assert.Empty(writes);
        foreach (var store in stores)
        {
            await CheckBundles(store, 2);
            Assert.Equal(before[store.Owner] + 1, revision.Read(store.Owner));
        }
    }

    [Fact]
    public async Task FirstLanguagePackUpgradeKeepsAdministratorEditsAndDoesNotPublishDrafts()
    {
        var owner = long.Parse(Id(await NewOwner()));
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(owner));
        var cfg = services.GetRequiredService<IConfiguration>();
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var seed = InterfaceSeed();
        foreach (var (code, latest) in seed)
        {
            var pack = PackFor(store, code);
            var old = OldInterfacePack(code, latest!);
            if (code == "en-US")
            {
                var language = store.Get<Language>(pack.LanguageId);
                language.PublishedVersion = 7;
                store.Save(language, language.Version);
                old["wave.orgId"] = "Our department";
                old["oa.printHint"] = "Enter an application ID you can access to preview data. Field visibility follows workflow permissions.";
                old["custom.live"] = "Published by the administrator";
                old["wave.primaryKeyId"] = "A custom label for a retired key";
                Assert.True(old.Remove("common.add"));
            }
            pack.Published = old.ToJsonString();
            old["wave.ownerUserId"] = "Draft owner";
            old["custom.pending"] = "Not yet published";
            old.Remove("wave.transferId");
            pack.Draft = old.ToJsonString();
            pack.SeedSnapshot = null;
            store.Save(pack, pack.Version);
        }
        var before = revision.Read(owner);
        Assert.Throws<OperationCanceledException>(() => store.Atomic<bool>(() =>
        {
            LanguageSeed.Apply(store, cfg, revision);
            Assert.NotNull(PackFor(store, "en-US").SeedSnapshot);
            Assert.Equal(before, revision.Read(owner));
            throw new OperationCanceledException();
        }));
        Assert.Null(PackFor(store, "en-US").SeedSnapshot);
        Assert.Equal(before, revision.Read(owner));

        LanguageSeed.Apply(store, cfg, revision);
        Assert.Equal(before + 1, revision.Read(owner));
        foreach (var (code, latest) in seed)
        {
            var bundle = await Call($"languages/{code}/bundle");
            var draft = await Call($"languages/{code}/draft");
            Assert.Equal(code == "en-US" ? 8 : 2, Number(bundle, "publishedVersion"));
            var expected = latest!.DeepClone();
            if (code == "en-US")
            {
                expected["wave.orgId"] = "Our department";
                expected["custom.live"] = "Published by the administrator";
                expected["wave.primaryKeyId"] = "A custom label for a retired key";
                expected.AsObject().Remove("common.add");
            }
            Assert.True(JsonNode.DeepEquals(expected, bundle["texts"]));
            expected["wave.ownerUserId"] = "Draft owner";
            expected["custom.pending"] = "Not yet published";
            expected.AsObject().Remove("wave.transferId");
            Assert.True(JsonNode.DeepEquals(expected, draft["texts"]));
            Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(PackFor(store, code).SeedSnapshot!)));
        }
    }

    [Fact]
    public async Task LanguagePackThreeWayMergeHonorsIndependentEditsDeletionsAndVersionBoundaries()
    {
        var owner = long.Parse(Id(await NewOwner(2)));
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(owner));
        var cfg = services.GetRequiredService<IConfiguration>();
        var revision = services.GetRequiredService<IDictionaryRevision>();
        const string code = "zh-CN";
        var latest = InterfaceSeed()[code]!.AsObject();
        var pack = PackFor(store, code);
        var baseline = latest.DeepClone().AsObject();
        baseline["insights.public"] = "旧内置值";
        baseline["wave.orgId"] = "旧组织";
        baseline["retired.text"] = "已退役";
        baseline.Remove("oa.printHint");
        pack.SeedSnapshot = baseline.ToJsonString();
        var published = baseline.DeepClone().AsObject();
        published["wave.orgId"] = "企业的组织";
        published["oa.printHint"] = "已有的同名自定义键";
        pack.Published = published.ToJsonString();
        var draft = baseline.DeepClone().AsObject();
        draft["insights.public"] = "草稿范围";
        draft["retired.text"] = "草稿还在使用";
        draft.Remove("wave.transferId");
        pack.Draft = draft.ToJsonString();
        store.Save(pack, pack.Version);
        var before = revision.Read(owner);
        LanguageSeed.Apply(store, cfg, revision);
        published["insights.public"] = latest["insights.public"]!.DeepClone();
        published.Remove("retired.text");
        draft["wave.orgId"] = latest["wave.orgId"]!.DeepClone();
        draft["oa.printHint"] = latest["oa.printHint"]!.DeepClone();
        var merged = PackFor(store, code);
        Assert.True(JsonNode.DeepEquals(published, JsonNode.Parse(merged.Published)));
        Assert.True(JsonNode.DeepEquals(draft, JsonNode.Parse(merged.Draft)));
        Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(merged.SeedSnapshot!)));
        Assert.Equal(2, store.Get<Language>(merged.LanguageId).PublishedVersion);
        Assert.Equal(before + 1, revision.Read(owner));

        // 只更新草稿时仍应拒绝旧草稿版本，但线上版本不得递增。
        var stale = latest.DeepClone();
        stale["wave.orgId"] = "旧组织";
        merged.SeedSnapshot = stale.ToJsonString();
        draft["wave.orgId"] = "旧组织";
        merged.Draft = draft.ToJsonString();
        store.Save(merged, merged.Version);
        LanguageSeed.Apply(store, cfg, revision);
        var refreshed = PackFor(store, code);
        Assert.Equal(merged.Version + 1, refreshed.Version);
        Assert.Equal(merged.Published, refreshed.Published);
        Assert.Equal(latest["wave.orgId"]!.ToString(), JsonNode.Parse(refreshed.Draft)!["wave.orgId"]!.ToString());
        Assert.Equal(2, store.Get<Language>(refreshed.LanguageId).PublishedVersion);
        Assert.Equal(before + 2, revision.Read(owner));

        // 两份副本均无需修改时，仅登记新基准，无需使页面和缓存失效。
        stale = latest.DeepClone();
        stale["insights.public"] = "更早的范围";
        refreshed.SeedSnapshot = stale.ToJsonString();
        store.Save(refreshed, refreshed.Version);
        refreshed = PackFor(store, code);
        LanguageSeed.Apply(store, cfg, revision);
        var tracked = PackFor(store, code);
        Assert.True(JsonNode.DeepEquals(latest, JsonNode.Parse(tracked.SeedSnapshot!)));
        Assert.Equal((refreshed.Draft, refreshed.Published, refreshed.Version, refreshed.UpdatedAt),
            (tracked.Draft, tracked.Published, tracked.Version, tracked.UpdatedAt));
        Assert.Equal(2, store.Get<Language>(tracked.LanguageId).PublishedVersion);
        Assert.Equal(before + 2, revision.Read(owner));
    }
}
