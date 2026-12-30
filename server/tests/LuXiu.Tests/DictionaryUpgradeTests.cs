using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1, 22)]
    [InlineData(2, 22)]
    [InlineData(1, 39)]
    [InlineData(2, 39)]
    [InlineData(1, 52)]
    [InlineData(2, 52)]
    [InlineData(1, 71)]
    [InlineData(2, 71)]
    public async Task ExistingTenantUpgradesAllDictionariesAndRefreshesCachedOptions(int kind, int originalCount)
    {
        var tenantId = long.Parse(Id(await NewOwner(kind)));
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(tenantId));
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var added = WorkspaceOptionValues.Keys.ToList();
        if (originalCount < 71) added.AddRange(OaOptionValues.Keys);
        if (originalCount < 52) added.AddRange(AdministrationOptions.Keys);
        if (originalCount == 22)
            added.AddRange(["notice_status", "file_state", "file_visibility", "notice_audience", "log_source",
                "log_type", "log_level", "access_realm", "log_result", "notice_content_format", "expiry_channel",
                "open_record_mode", "oa_delivery_state", "oa_hook_event", "lock_state", "report_aggregate", "report_sort_direction"]);

        // 仅在测试租户内模拟各版本升级起点，保留一条企业自定义默认项。
        var types = store.Rows<DictType>().ToList().ToDictionary(d => d.Code);
        Assert.Equal(BuiltInDictionaryCount, types.Count);
        var missing = added.Select(code => types[code].Id).ToArray();
        var custom = store.Atomic(() =>
        {
            store.Db.Deleteable<DictItem>().Where(i => i.TenantId == tenantId && missing.Contains(i.DictTypeId)).ExecuteCommand();
            store.Db.Deleteable<DictType>().Where(d => d.TenantId == tenantId && missing.Contains(d.Id)).ExecuteCommand();
            return store.Add(new DictItem { DictTypeId = types["employee_status"].Id, Code = "REST", Value = "REST",
                Label = "调休", Status = 1, IsDefault = true, OrderNo = 27 });
        });
        revision.Invalidate(tenantId);
        var before = revision.Read(tenantId);
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            Language(language);
            var cached = (await Call("dicts/all")).AsObject();
            Assert.Equal(originalCount, cached.Count);
            Assert.All(added, code => Assert.False(cached.ContainsKey(code)));
        }

        // 外层事务回滚时，补种记录和提交后的缓存失效都应撤销。
        Assert.Throws<OperationCanceledException>(() => store.Atomic<bool>(() =>
        {
            DictionarySeed.Apply(store, revision);
            Assert.Equal(BuiltInDictionaryCount, store.Rows<DictType>().Count());
            Assert.Equal(before, revision.Read(tenantId));
            throw new OperationCanceledException();
        }));
        Assert.Equal(originalCount, store.Rows<DictType>().Count());
        Assert.Equal(before, revision.Read(tenantId));

        bootstrap.Initialize();
        Assert.Equal(BuiltInDictionaryCount, store.Rows<DictType>().Count());
        var after = revision.Read(tenantId);
        Assert.Equal(before + 1, after);
        Language("en-US");
        var expected = AdministrationOptions.Concat(OaOptionValues).Concat(WorkspaceOptionValues);
        AssertBusinessOptions((await Call("dicts/all")).AsObject(), expected, "en-US");
        Language("zh-CN");
        var all = (await Call("dicts/all")).AsObject();
        Assert.Equal(BuiltInDictionaryCount, all.Count);
        AssertBusinessOptions(all, expected, "zh-CN");
        var dictionaryOptions = (await Call(OaDefs + "/dictionary-options")).AsArray();
        Assert.Equal(all.Select(pair => pair.Key).Order(), dictionaryOptions.Select(o => o!["value"]!.GetValue<string>()).Order());
        var typeIds = store.Rows<DictType>().Select(t => t.Id).ToList().Order().ToArray();
        var ids = store.Rows<DictItem>().Select(i => i.Id).ToList().Order().ToArray();
        bootstrap.Initialize();
        Assert.Equal(after, revision.Read(tenantId));
        Assert.Equal(typeIds, store.Rows<DictType>().Select(t => t.Id).ToList().Order().ToArray());
        Assert.Equal(ids, store.Rows<DictItem>().Select(i => i.Id).ToList().Order().ToArray());
        foreach (var code in added)
            Assert.Equal(Dictionaries.Enums[code].Select(o => o.Value), all[code]!.AsArray().Select(i => i!["value"]!.ToString()));
        var kept = all["employee_status"]!.AsArray().Single(i => Id(i!) == custom.Id.ToString())!;
        Assert.Equal("调休", kept["label"]!.ToString());
        Assert.True(kept["isDefault"]!.GetValue<bool>());
        Assert.Equal(27, Number(kept, "orderNo"));
        var datasets = (await Call("reports/options"))["datasets"]!.AsArray();
        foreach (var (source, key, code) in new[] { ("notices", "status", "notice_status"), ("files", "state", "file_state") })
        {
            var filters = datasets.First(d => d!["sourceType"]!.ToString() == source)!["filters"]!.AsArray();
            var options = filters.Single(f => f!["key"]!.ToString() == key)!["options"]!.AsArray();
            Assert.Equal(all[code]!.AsArray().Select(i => i!["value"]!.ToString()), options.Select(i => i!["value"]!.ToString()));
        }
    }
}
