using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task OnlyPlatformCanCreateAndEditPlatformMenus()
    {
        await Login();
        var input = new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, code = "operationsGroup", scope = "PLATFORM", menuType = "GROUP", title = "Operations" };
        var menu = await Call("menus", input, 201);
        Assert.Equal("PLATFORM", menu["scope"]!.ToString());
        menu["title"] = "Platform operations";
        var updated = await Call("menus/" + Id(menu), menu, method: "PUT");
        Assert.Equal("Platform operations", updated["title"]!.ToString());
        await Call("menus", new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, code = "invalid", input.scope, input.menuType, input.title, permissionCode = "ops.view" }, 403);

        await Switch(Id(await CreateTenant()));
        await Call("menus/" + Id(menu), status: 404);
        await Call("menus", input, 403);
        await Call("menus", new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, input.code, scope = "COMMON", input.menuType, input.title }, 201);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TenantSnapshotsPreserveLocalValuesAndEnforceGrants(int kind)
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var main = db.Main;
        var admin = main.Get<User>(main.Get<Tenant>(Store.Platform).AdminUserId);
        Assert.Equal("platform", main.Get<Organization>(admin.OrgId).Code);
        var catalog = main.Rows<Menu>().ToList();
        Assert.Equal(5, catalog.Count(m => m.Scope == "PLATFORM"));
        Assert.All(catalog, m => Assert.Contains(m.Scope, new[] { "COMMON", "PLATFORM" }));
        var parameter = main.Rows<Parameter>().First(p => p.Code == ParameterSeed.SiteTitle);
        var tenant = await CreateTenant(kind, host.Password);
        var tid = long.Parse(Id(tenant));
        var local = db.For(main.Get<Tenant>(tid));
        var rows = local.Rows<Menu>().ToList();
        Assert.Contains(rows, r => r.Code == "icon-library" && r.PermissionCode == "ops.view");
        Assert.DoesNotContain(rows, r => r.Scope != "COMMON" || r.TenantId != tid);
        Assert.All(rows, r => Assert.True(r.ParentId == 0 || rows.Any(parent => parent.Id == r.ParentId)));
        var types = local.Rows<DictType>().Select(d => d.Id).ToList();
        Assert.NotEmpty(types);
        Assert.All(local.Rows<DictItem>().ToList(), d => Assert.Contains(d.DictTypeId, types));
        Assert.False(local.Rows<Region>().Any());
        Assert.Equal(main.Rows<Language>().Count(), local.Rows<Language>().Count());
        Assert.Equal(parameter.DefaultValue, local.Rows<Parameter>().First(p => p.Code == ParameterSeed.SiteTitle).DefaultValue);
        await Switch(Id(tenant));
        await OverridePolicy(ParameterSeed.SiteTitle, "Private title");
        Assert.Equal(parameter.DefaultValue, main.Get<Parameter>(parameter.Id).DefaultValue);
        await Call("parameters/" + parameter.Id, status: 404);
        await Call("tenants", status: 403);
        await Call("tenant-packages", status: 403);
        var custom = Id(await Call("menus", new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, code = "private", title = "Private", menuType = "GROUP", scope = "COMMON" }, 201));
        var menu = rows.Single(r => r.Code == "menus");
        menu.Title = "Private menu";
        await Call("menus/" + menu.Id, menu, method: "PUT");
        if (host.Services.GetService<IConnectionMultiplexer>()?.GetDatabase() is { } redis)
        {
            string Key(long owner) => $"{host.RedisNamespace}:{owner}:permission:probe";
            redis.StringSet(Key(Store.Platform), "platform", TimeSpan.FromMinutes(1));
            redis.StringSet(Key(tid), "tenant", TimeSpan.FromMinutes(1));
            await Call("ops/cache/clear", new { groupCode = "permission" });
            Assert.False(redis.KeyExists(Key(tid)));
            Assert.True(redis.KeyDelete(Key(Store.Platform)));
        }
        await Switch(Store.Platform.ToString());
        var path = $"tenants/{tid}/feature-grants";
        var subset = catalog.Where(m => m.Code == "menus").Select(m => m.Id).ToArray();
        var preview = await Call(path + "/preview", new { grantedMenuIds = subset });
        var changed = await Call(path, new { grantedMenuIds = subset, confirmedRemovedMenuIds = preview["removedMenuIds"], version = 1 }, method: "PUT");
        Assert.True(local.Rows<Menu>().First(m => m.Code == "user").Revoked);
        Assert.False(local.Get<Menu>(long.Parse(custom)).Revoked);
        var all = catalog.Where(m => m.Scope == "COMMON").Select(m => m.Id).ToArray();
        await Call(path, new { grantedMenuIds = all, version = Number(changed, "version") }, method: "PUT");
        Assert.False(local.Rows<Menu>().First(m => m.Code == "user").Revoked);
        Assert.Equal("Private menu", local.Get<Menu>(menu.Id).Title);

        // 模拟授权记录缺失且本地快照仍有业务菜单的情况。
        main.Remove(main.Rows<TenantFeatureGrant>().First(g => g.TenantId == tid));
        Assert.Empty((await Call(path))["grantedMenuIds"]!.AsArray());
        await Switch(tid.ToString());
        await Call("users", status: 403);
        var remaining = Flatten(await Call("menus/my")).Where(m => m["menuType"]!.ToString() != "GROUP")
            .Select(m => m["code"]!.ToString()).Order().ToArray();
        Assert.Equal(["account", "home", "messages"], remaining);
    }
}
