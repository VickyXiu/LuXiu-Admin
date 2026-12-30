using LuXiu.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;
using Xunit;

public partial class ApiTests
{
    private static readonly Dictionary<string, string> ExpectedMenuIcons = new()
    {
        ["home"] = "House", ["tenants"] = "OfficeBuilding", ["menus"] = "Menu",
        ["dept"] = "TreeSquareDot", ["position"] = "Briefcase", ["role"] = "UserSafety",
        ["user"] = "Usergroup", ["dict"] = "Notebook", ["account"] = "User",
        ["lang-texts"] = "Translate", ["audit-logs"] = "FileSafety", ["runtime-logs"] = "SystemLog"
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GlobalRouteIconsAndRevokedGrantsTakeEffectForExistingSessions(int kind)
    {
        using var isolated = new Host();
        var system = new ApiTests(isolated);
        var tenant = new ApiTests(isolated);
        using var systemHttp = system.api;
        using var tenantHttp = tenant.api;
        await system.Login();
        var customer = await system.CreateTenant(kind, isolated.Password);
        tenant.Token(await tenant.Call("auth/login", new { account = "owner", password = isolated.Password, tenantId = Id(customer) }));
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var catalog = db.Main.Rows<Menu>().Where(m => m.BuiltIn).ToList();
        Assert.Equal(40, catalog.Count(m => m.MenuType == "ROUTE"));
        Assert.Equal(10, catalog.Count(m => m.MenuType == "GROUP"));
        Assert.All(catalog, m =>
        {
            Assert.Equal(SeedId.For<Menu>(m.Code), m.Id);
            Assert.False(string.IsNullOrWhiteSpace(m.Icon) || m.Icon == "Document", m.Code);
        });
        foreach (var (code, icon) in ExpectedMenuIcons) Assert.Equal(icon, catalog.Single(m => m.Code == code).Icon);
        var systemTree = Flatten(await system.Call("menus/my")).ToList();
        var page = systemTree.Single(m => m["code"]!.ToString() == "dept");
        var pageId = Id(page);
        var tenantTree = Flatten(await tenant.Call("menus/my")).ToList();
        Assert.DoesNotContain(tenantTree, m => m["superAdminOnly"]!.GetValue<bool>());
        Assert.Contains(tenantTree, m => Id(m) == pageId);
        await tenant.Call("menus", status: 403);
        await tenant.Call("menus/" + pageId, page, 403, "PUT");
        page["icon"] = "OfficeBuilding";
        await system.Call("menus/" + pageId, page, method: "PUT");
        Assert.Equal("OfficeBuilding", Flatten(await tenant.Call("menus/my")).Single(m => Id(m) == pageId)["icon"]!.ToString());
        var grantPath = "tenants/" + Id(customer) + "/feature-grants";
        var grant = await system.Call(grantPath);
        var selected = grant["grantedMenuIds"]!.AsArray().Select(x => x!.ToString()).ToArray();
        var remove = catalog.Where(m => m.Id.ToString() == pageId || m.ParentId.ToString() == pageId).Select(m => m.Id.ToString()).ToArray();
        await system.Call(grantPath, new { grantedMenuIds = selected.Except(remove), confirmedRemovedMenuIds = remove, version = grant["version"]!.GetValue<int>() }, method: "PUT");
        Assert.DoesNotContain(Flatten(await tenant.Call("menus/my")), m => Id(m) == pageId);
        Assert.DoesNotContain((await tenant.Call("auth/me"))["permissions"]!.AsArray(), v => v!.ToString() == "dept.view");
        await system.Switch(Id(customer));
        Assert.Contains(Flatten(await system.Call("menus/my")), m => Id(m) == pageId);
        Assert.DoesNotContain(Flatten(await system.Call("roles/grantable-menus")), m => Id(m) == pageId || m["superAdminOnly"]!.GetValue<bool>());
        await system.Call("roles", new { code = "revoked", name = "revoked", status = 1, sortNo = 0,
            dataScope = 4, menuIds = new[] { pageId } }, 403);

        // 多个路由共用 ops.view 时，精确的菜单授权不能隐式放行其他路由。
        var allowed = catalog.Single(m => m.Code == "ops-monitor");
        var role = await tenant.Call("roles", new { code = "monitor", name = "Monitor", sortNo = 0,
            status = 1, dataScope = 4, menuIds = new[] { allowed.Id.ToString() } }, 201);
        await tenant.Call("users", new { account = "watch", realName = "Watch", status = 1, sortNo = 0,
            posId = await tenant.CreatePosition(), roleIds = new[] { Id(role) }, employeeStatus = "ACTIVE",
            employmentType = "FULL_TIME", initialPassword = isolated.Password }, 201);
        tenant.Token(await tenant.Call("auth/login", new { tenantId = Id(customer), account = "watch", password = isolated.Password }));
        var employeeTree = Flatten(await tenant.Call("menus/my")).Where(m => m["menuType"]!.ToString() == "ROUTE");
        Assert.Equal("ops-monitor", Assert.Single(employeeTree)["code"]!.ToString());
    }
}
