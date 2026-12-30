using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

public partial class ApiTests
{
    private const string SyncPath = "regions/sync-amap";
    private const string KeyCode = "region.amap_key";
    private const string StatusPath = SyncPath + "/status";

    private static async Task<WebApplication> AmapMock(Func<string, string, string, Task<object>> handle)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing", ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        var app = builder.Build();
        app.MapGet("/v3/config/district", async (HttpRequest request) =>
        {
            var q = request.Query;
            if (q["extensions"] != "base") return Results.BadRequest();
            return Results.Json(await handle(q["keywords"].ToString(), q["subdistrict"].ToString(), q["key"].ToString()));
        });
        await app.StartAsync();
        return app;
    }

    private static object Area(string adcode, string name, string level, params object[] districts) =>
        new { adcode, name, level, districts };
    private static object Tree(params object[] districts) => new { status = "1", infocode = "10000", districts };
    private static object China(params object[] provinces) => Tree(Area("100000", "中国", "country", provinces));

    private async Task<JsonNode> Finished(string expected = "SUCCEEDED")
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        while (true)
        {
            var status = await Call(StatusPath);
            if (status["status"]!.ToString() != "RUNNING")
            {
                Assert.Equal(expected, status["status"]!.ToString());
                Assert.NotNull(status["finishedAt"]);
                if (expected == "SUCCEEDED") Assert.Equal(100, Number(status, "progressPercent"));
                return status;
            }
            await Task.Delay(100, stop.Token);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task EmptyRegionDirectoriesSyncIndependentlyAfterTenantCreation(int kind)
    {
        await using var mock = await AmapMock((code, _, _) => Task.FromResult(code switch
        {
            "100000" => China(Area("440000", "广东省", "province", Area("440300", "深圳市", "city",
                Area("440305", "南山区", "district"))), Area("710000", "台湾省", "province")),
            "440300" => Tree(Area(code, "深圳市", "city", Area("440305", "南山区", "district",
                Area("440305", "粤海街道", "street")))),
            _ => throw new InvalidOperationException()
        }));
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var system = new ApiTests(testHost);
        var company = new ApiTests(testHost);
        using var p = system.api;
        using var c = company.api;
        using var scope = testHost.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await system.Login();
        Assert.Equal(0, db.Main.Rows<Region>().Count());
        Assert.Empty((await system.Call("regions")).AsArray());
        await system.EditSetting(KeyCode, Guid.NewGuid().ToString("N"));
        await system.Call(SyncPath, new { });
        Assert.Equal(5, Number(await system.Finished(), "createdCount"));
        var globalArea = Assert.Single((await system.Call("regions?keyword=南山&level=3")).AsArray())!;

        // 未在企业同步区划时直接使用全局区划，不复制记录。
        var tenantId = Id(await system.CreateTenant(kind, testHost.Password));
        var local = db.For(db.Main.Get<Tenant>(long.Parse(tenantId)));
        company.Token(await company.Call("auth/login", new { tenantId, account = "owner", password = testHost.Password }));
        Assert.Equal(0, local.Rows<Region>().Count());
        Assert.Equal(5, (await company.Call("regions")).AsArray().Count);
        Assert.Equal(2, (await company.Call("regions?parentId=0&enabledOnly=true")).AsArray().Count);
        Assert.Equal(Id(globalArea), Id(await company.Call("regions/" + Id(globalArea))));
        await company.EditSetting(KeyCode, Guid.NewGuid().ToString("N"));

        await company.Call(SyncPath, new { provinceCodes = new[] { "440000" } });
        Assert.Equal(4, Number(await company.Finished(), "createdCount"));
        Assert.Equal(4, local.Rows<Region>().Count());
        Assert.Equal(5, db.Main.Rows<Region>().Count());
        var province = Assert.Single((await company.Call("regions?parentId=0&enabledOnly=true")).AsArray())!;
        Assert.True(province["hasChildren"]!.GetValue<bool>());
        var city = Assert.Single((await company.Call("regions?parentId=" + Id(province))).AsArray())!;
        var area = Assert.Single((await company.Call("regions?keyword=南山&level=3&parentId=" + Id(city))).AsArray())!;
        Assert.NotEqual(Id(globalArea), Id(area));
        var street = Assert.Single((await company.Call("regions?parentId=" + Id(area))).AsArray())!;
        Assert.False(street["hasChildren"]!.GetValue<bool>());
        var detail = await company.Call("regions/" + Id(street));
        Assert.Equal(new[] { "440000", "440300", "440305", street["code"]!.ToString() },
            detail["ancestors"]!.AsArray().Select(r => r!["code"]!.ToString()));
        await company.Call("regions/" + Id(globalArea), status: 404);
        await company.Call("regions/reset", method: "POST");
        Assert.False(local.Rows<Region>().Any());
        Assert.Equal(Id(globalArea), Id(await company.Call("regions/" + Id(globalArea))));
    }

    [Fact]
    public async Task AmapFourLevelsRetryPreserveAndRepeat()
    {
        var attempts = 0;
        var reject = false;
        var calls = new ConcurrentQueue<string>();
        await using var mock = await AmapMock((code, depth, key) =>
        {
            calls.Enqueue(code + "/" + depth);
            object Reply()
            {
                if (code == "100000")
                {
                    if (++attempts <= 2) return new { status = "0", infocode = attempts == 1 ? "10019" : "10021" };
                    return China(Area("440000", "广东省", "province", Area("440300", "深圳市", "city",
                        Area("440305", reject ? "不得写入" : "南山区", "district")), Area("441900", "东莞市", "city")),
                        Area("710000", "台湾省", "province"), Area("810000", "香港特别行政区", "province"),
                        Area("820000", "澳门特别行政区", "province"));
                }
                if (reject) return new { status = "0", infocode = "10001", info = key };
                if (code == "441900") return Tree(Area(code, "东莞市", "city", Area(code, "莞城街道", "street")));
                var streets = new[] { Area("440305", "粤海街道", "street"), Area("440305", "南山街道", "street") };
                if (attempts > 3) Array.Reverse(streets);
                return Tree(Area(code, "深圳市", "city", Area("440305", "南山区", "district", streets)));
            }
            return Task.FromResult(Reply());
        });
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var a = new ApiTests(testHost);
        using var http = a.api;
        await a.Login();
        Assert.Equal("IDLE", (await a.Call(StatusPath))["status"]!.ToString());
        Assert.Equal(ErrorCodes.RegionAmapKeyMissing, (await a.Call(SyncPath, new { }, 400))["code"]!.ToString());
        foreach (var maxLevel in new[] { 2, 5 })
            Assert.Equal(ErrorCodes.RegionAmapLevelInvalid, (await a.Call(SyncPath, new { maxLevel }, 400))["code"]!.ToString());
        foreach (var invalid in new[] { " x", "x y", "a\nb", new string('a', 129) })
            await a.EditSetting(KeyCode, invalid, 400);
        var secret = Guid.NewGuid().ToString("N");
        var saved = await a.EditSetting(KeyCode, secret);
        Assert.Equal("region", saved["groupCode"]!.ToString());
        string id;
        using (var setup = testHost.Services.CreateScope())
        {
            var store = setup.ServiceProvider.GetRequiredService<Database>().Main;
            var original = store.Add(new Region { Code = "440305", Name = "Before", Level = 3, Status = 2, Remark = "Keep" });
            id = original.Id.ToString();
        }
        var started = await a.Call(SyncPath, new { });
        Assert.Equal("RUNNING", started["status"]!.ToString());
        Assert.Equal(4, Number(started, "maxLevel"));
        Assert.Empty(started["provinceCodes"]!.AsArray());
        Assert.Equal(ErrorCodes.RegionAmapBusy, (await a.Call(SyncPath, new { }, 409))["code"]!.ToString());
        var first = await a.Finished();
        Assert.Equal(3, Number(first, "completedBatches"));
        Assert.Equal(3, Number(first, "totalBatches"));
        Assert.Equal(new[] { "100000/3", "100000/3", "100000/3", "440300/2", "441900/2" }, calls.ToArray());
        var after = await a.Call("regions/" + id);
        Assert.Equal("南山区", after["name"]!.ToString());
        Assert.Equal("Keep", after["remark"]!.ToString());
        Assert.Equal(2, Number(after, "status"));
        var streetPath = "regions?parentId=" + id;
        var streets = (await a.Call(streetPath)).AsArray();
        Assert.Equal(2, streets.Count);
        Assert.Equal(2, streets.Select(s => s!["code"]!.ToString()).Distinct().Count());
        Assert.All(streets, s =>
        {
            Assert.Equal(4, Number(s!, "level"));
            Assert.Matches("^440305-s[0-9a-f]{20}$", s!["code"]!.ToString());
        });
        var direct = Assert.Single((await a.Call("regions?keyword=莞城")).AsArray())!;
        Assert.Equal(4, Number(direct, "level"));
        await a.Call(SyncPath, new { maxLevel = 4, provinceCodes = Array.Empty<string>() });
        var again = await a.Finished();
        Assert.Equal(0, Number(again, "createdCount"));
        Assert.Equal(0, Number(again, "updatedCount"));
        Assert.Equal(Number(again, "totalCount"), Number(again, "unchangedCount"));
        Assert.True(JsonNode.DeepEquals(streets, await a.Call(streetPath)));
        reject = true;
        await a.Call(SyncPath, new { });
        var failed = await a.Finished("FAILED");
        Assert.DoesNotContain(secret, failed.ToString());
        Assert.Equal("南山区", (await a.Call("regions/" + id))["name"]!.ToString());
        using var scope = testHost.Services.CreateScope();
        var logs = scope.ServiceProvider.GetRequiredService<Database>().Main.Rows<AuditLog>()
            .Where(l => l.Action == "REGION_AMAP_SYNC").ToList();
        Assert.Equal(3, logs.Count);
        Assert.Contains(logs, l => l.StatusCode == 502);
        Assert.All(logs, l => Assert.DoesNotContain(secret, l.Detail));
    }

    [Fact]
    public async Task AmapSourceLevelsSurviveSkippedParentsAndCorrectExistingRows()
    {
        var calls = new ConcurrentQueue<string>();
        await using var mock = await AmapMock((code, depth, _) =>
        {
            calls.Enqueue(code + "/" + depth);
            return Task.FromResult(code switch
            {
                "100000" => China(
                    Area("440000", "广东省", "province", Area("441900", "东莞市", "city")),
                    Area("460000", "海南省", "province", Area("469005", "文昌市", "district")),
                    Area("330000", "浙江省", "province", Area("330100", "杭州市", "city"))),
                "441900" => Tree(Area(code, "东莞市", "city",
                    Area(code, "万江街道", "street"), Area(code, "厚街镇", "street"))),
                "469005" => Tree(Area(code, "文昌市", "district", Area(code, "文城镇", "street"))),
                _ => throw new InvalidOperationException()
            });
        });
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var a = new ApiTests(testHost);
        using var http = a.api;
        await a.Login();
        await a.EditSetting(KeyCode, Guid.NewGuid().ToString("N"));
        var input = new { provinceCodes = new[] { "440000", "460000" } };
        await a.Call(SyncPath, input);
        Assert.Equal(7, Number(await a.Finished(), "totalCount"));
        Assert.Equal(new[] { "100000/3", "441900/2", "469005/2" }, calls.ToArray());

        async Task<JsonNode> CheckBranch(string parentCode, int parentLevel, string streetName)
        {
            var parent = Assert.Single((await a.Call($"regions?keyword={parentCode}&level={parentLevel}")).AsArray())!;
            var children = (await a.Call($"regions?parentId={Id(parent)}&level=4")).AsArray();
            var street = children.Single(s => s!["name"]!.ToString() == streetName)!;
            Assert.Equal(Id(parent), street["parentId"]!.ToString());
            var detail = await a.Call("regions/" + Id(street));
            Assert.Equal(new[] { 1, parentLevel, 4 }, detail["ancestors"]!.AsArray().Select(n => Number(n!, "level")));
            return street;
        }

        var wanjiang = await CheckBranch("441900", 2, "万江街道");
        await CheckBranch("441900", 2, "厚街镇");
        var wencheng = await CheckBranch("469005", 3, "文城镇");
        // 在隔离库中复现旧版按深度写入的错误数据。
        using (var setup = testHost.Services.CreateScope())
        {
            var store = setup.ServiceProvider.GetRequiredService<Database>().Main;
            var street = store.Get<Region>(long.Parse(Id(wanjiang)));
            street.Level = 3;
            street.Status = 2;
            street.Remark = "Keep";
            store.Save(street, street.Version);
            var county = store.Get<Region>(long.Parse(wencheng["parentId"]!.ToString()));
            county.Level = 2;
            store.Save(county, county.Version);
        }
        await a.Call(SyncPath, input);
        var fixedRows = await a.Finished();
        Assert.Equal(2, Number(fixedRows, "updatedCount"));
        Assert.Equal(0, Number(fixedRows, "createdCount"));
        var corrected = await CheckBranch("441900", 2, "万江街道");
        Assert.Equal(Id(wanjiang), Id(corrected));
        Assert.Equal(2, Number(corrected, "status"));
        Assert.Equal("Keep", corrected["remark"]!.ToString());
        Assert.Equal(Id(wencheng), Id(await CheckBranch("469005", 3, "文城镇")));
        await a.Call(SyncPath, input);
        Assert.Equal(7, Number(await a.Finished(), "unchangedCount"));
    }

    [Fact]
    public async Task AmapProvinceFilterOnlyFetchesSelectedCities()
    {
        var calls = new ConcurrentQueue<string>();
        await using var mock = await AmapMock((code, depth, _) =>
        {
            calls.Enqueue(code + "/" + depth);
            var district = Area("330106", "西湖区", "district", Area("330106", "西溪街道", "street"));
            return Task.FromResult(code == "100000"
                ? China(Area("330000", "浙江省", "province", Area("330100", "杭州市", "city", district)),
                    Area("440000", "不得更新", "province", Area("440300", "深圳市", "city")))
                : Tree(Area(code, "杭州市", "city", district)));
        });
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var a = new ApiTests(testHost);
        using var http = a.api;
        await a.Login();
        await a.EditSetting(KeyCode, Guid.NewGuid().ToString("N"));
        foreach (var invalid in new[] { "330100", "990000", "A3", "" })
            await a.Call(SyncPath, new { provinceCodes = new[] { invalid } }, 400);
        var input = new { provinceCodes = new[] { "330000", "33" } };
        await a.Call(SyncPath, input);
        var first = await a.Finished();
        Assert.Equal("330000", Assert.Single(first["provinceCodes"]!.AsArray())!.ToString());
        Assert.Equal(4, Number(first, "totalCount"));
        Assert.Equal(2, Number(first, "totalBatches"));
        Assert.Equal(new[] { "100000/3", "330100/2" }, calls.ToArray());
        Assert.Equal(4, Number(first, "createdCount"));
        Assert.Empty((await a.Call("regions?keyword=440000")).AsArray());
        var street = Assert.Single((await a.Call("regions?keyword=西溪街道")).AsArray())!;
        await a.Call(SyncPath, input);
        Assert.Equal(4, Number(await a.Finished(), "unchangedCount"));
        var saved = await a.Call("regions/" + Id(street));
        Assert.Equal("西溪街道", saved["name"]!.ToString());
        Assert.Equal(4, saved["ancestors"]!.AsArray().Count);
        Assert.False(saved["hasChildren"]!.GetValue<bool>());
    }

    [Fact]
    public async Task AmapLargeTreeIsBatchedAndIdempotent()
    {
        var streets = Enumerable.Range(1, 40000).Select(i => Area("440305", $"街道{i:D5}", "street")).ToArray();
        var district = Area("440305", "南山区", "district");
        var country = China(Area("440000", "广东省", "province", Area("440300", "深圳市", "city", district)));
        var city = Tree(Area("440300", "深圳市", "city", Area("440305", "南山区", "district", streets)));
        await using var mock = await AmapMock((code, _, _) => Task.FromResult(code == "100000" ? country : city));
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var a = new ApiTests(testHost);
        using var http = a.api;
        await a.Login();
        await a.EditSetting(KeyCode, Guid.NewGuid().ToString("N"));
        await a.Call(SyncPath, new { });
        var first = await a.Finished();
        Assert.Equal(40003, Number(first, "createdCount"));
        using var scope = testHost.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<Database>().Main;
        Assert.Equal(40000, store.Rows<Region>().Count(r => r.Level == 4));
        await a.Call(SyncPath, new { });
        var second = await a.Finished();
        Assert.Equal(40003, Number(second, "unchangedCount"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AmapTenantKeyAndConcurrentSyncAreIsolated(int kind)
    {
        var globalKey = Guid.NewGuid().ToString("N");
        var ownKey = Guid.NewGuid().ToString("N");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = 0;
        await using var mock = await AmapMock(async (code, depth, key) =>
        {
            if (code != "100000" || depth != "3") throw new InvalidOperationException();
            if (Interlocked.Increment(ref first) == 1)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(20));
            }
            return China(Area("110000", "北京市", "province", Area("110100", "北京市", "city",
                Area("110101", key == ownKey ? "Local" : key == globalKey ? "Inherited" : "Wrong", "district"))),
                Area("460000", "海南省", "province", Area("469005", "文昌市", "district")));
        });
        using var testHost = new Host { AmapEndpoint = mock.Urls.Single() };
        var system = new ApiTests(testHost);
        var company = new ApiTests(testHost);
        using var p = system.api;
        using var c = company.api;
        var tenantId = Id(await company.NewOwner(kind));
        await system.Login();
        await system.EditSetting(KeyCode, globalKey);
        var input = new { maxLevel = 3 };
        await system.Call(SyncPath, input);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Assert.Equal("IDLE", (await company.Call(StatusPath))["status"]!.ToString());
            await company.Call(SyncPath, input);
            var done = await company.Finished();
            Assert.Equal(1, Number(done, "totalBatches"));
            Assert.Equal("RUNNING", (await system.Call(StatusPath))["status"]!.ToString());
        }
        finally { release.TrySetResult(); }
        await system.Finished();
        const string path = "regions?keyword=110101";
        Assert.Equal("Inherited", (await company.Call(path))[0]!["name"]!.ToString());
        await company.EditSetting(KeyCode, ownKey);
        await company.Call(SyncPath, input);
        await company.Finished();
        Assert.Equal("Local", (await company.Call(path))[0]!["name"]!.ToString());
        Assert.Equal("Inherited", (await system.Call(path))[0]!["name"]!.ToString());
        Assert.Equal(3, Number((await company.Call("regions?keyword=469005"))[0]!, "level"));
        await company.Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await company.CreatePosition(), account = "ordinary", realName = "Member", initialPassword = testHost.Password }, 201);
        company.Token(await company.Call("auth/login", new { tenantId, account = "ordinary", password = testHost.Password }));
        await company.Call(SyncPath, input, 403);
        await company.Call(StatusPath, status: 403);
    }
}
