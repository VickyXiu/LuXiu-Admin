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
    public async Task PlatformAndTenantSnapshotsHaveSemanticRouteIcons(int kind)
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var platform = db.Main.Rows<Menu>().Where(m => m.BuiltIn && m.MenuType == "ROUTE").ToList();
        Assert.All(platform, m => Assert.False(string.IsNullOrWhiteSpace(m.Icon), m.Code));
        foreach (var (code, icon) in ExpectedMenuIcons)
            Assert.Equal(icon, platform.Single(m => m.Code == code).Icon);

        var tenantId = Id(await CreateTenant(kind));
        var tenant = db.For(db.Main.Get<Tenant>(long.Parse(tenantId)));
        var routes = tenant.Rows<Menu>().Where(m => m.BuiltIn && m.MenuType == "ROUTE").ToList();
        Assert.DoesNotContain(routes, m => m.Code == "tenants");
        Assert.Equal(platform.Where(m => m.Scope == "COMMON").Select(m => (m.Code, m.Icon)).Order(),
            routes.Select(m => (m.Code, m.Icon)).Order());
        await Switch(tenantId);
        var tree = Flatten(await Call("menus/my")).ToDictionary(n => n["code"]!.ToString());
        foreach (var (code, icon) in ExpectedMenuIcons.Where(pair => pair.Key != "tenants"))
            Assert.Equal(icon, tree[code]["icon"]!.ToString());
    }

    [Fact]
    public async Task StartupRepairsOnlyBlankOrOriginalBuiltInIconsAcrossTenantStoresOnce()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var shared = db.For(db.Main.Get<Tenant>(long.Parse(Id(await client.CreateTenant(1)))));
        var separate = db.For(db.Main.Get<Tenant>(long.Parse(Id(await client.CreateTenant(2)))));
        var stores = new[] { db.Main, shared, separate };
        var writes = new HashSet<long>();
        foreach (var store in stores)
        {
            store.Atomic(() =>
            {
                foreach (var menu in store.Rows<Menu>().ToList().Where(m => ExpectedMenuIcons.ContainsKey(m.Code) || m.Code == "files"))
                {
                    menu.Icon = menu.Code == "home" ? " \t　" : "";
                    if (menu.Code is "lang-texts" or "audit-logs" or "runtime-logs") menu.Icon = "Document";
                    if (store == shared && menu.Code == "audit-logs") menu.Icon = "   ";
                    if (store == separate && menu.Code == "runtime-logs") menu.Icon = "CustomLogs";
                    if (store == separate && menu.Code == "lang-texts") menu.BuiltIn = false;
                    if (store == shared && menu.Code == "account") menu.Icon = "Document";
                    if (store == shared && menu.Code == "position") menu.BuiltIn = false;
                    if (store == separate && menu.Code == "role") menu.Revoked = true;
                    if (store == separate && menu.Code == "dict") menu.IsDeleted = true;
                    if (store != db.Main && menu.Code == "user") menu.Icon = "CustomAccount";
                    store.Save(menu, menu.Version);
                }
                return true;
            });
            store.Db.Aop.OnLogExecuting = (sql, _) =>
            {
                if (sql.Contains("sys_menu", StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(sql, @"^\s*(INSERT|UPDATE|DELETE)\b", RegexOptions.IgnoreCase)) writes.Add(store.Owner);
            };
        }

        static List<Menu> Read(Store store) => store.Rows<Menu>().ClearFilter()
            .Where(m => m.TenantId == store.Owner).OrderBy(m => m.Id).ToList();
        var before = stores.ToDictionary(s => s.Owner, Read);
        var startup = services.GetRequiredService<Bootstrap>();
        var config = services.GetRequiredService<IConfiguration>();
        const string seedKey = "Database:Initialization:InitializeSeedData";
        var enabled = config[seedKey];
        try
        {
            config[seedKey] = "false";
            startup.Initialize();
            Assert.Empty(writes);
        }
        finally { config[seedKey] = enabled; }

        await client.Switch(shared.Owner.ToString());
        async Task<string> HomeIcon() => Flatten(await client.Call("menus/my"))
            .Single(m => m["code"]!.ToString() == "home")["icon"]!.ToString();
        Assert.True(string.IsNullOrWhiteSpace(await HomeIcon()));
        startup.Initialize();
        Assert.Equal("House", await HomeIcon());
        Assert.Equal(stores.Select(s => s.Owner).Order(), writes.Order());
        foreach (var store in stores)
        {
            var original = before[store.Owner];
            var actual = Read(store);
            Assert.Equal(original.Select(m => m.Id), actual.Select(m => m.Id));
            foreach (var (old, row) in original.Zip(actual))
            {
                var originalDocument = old.Icon == "Document" && old.Code is "lang-texts" or "audit-logs" or "runtime-logs";
                var repair = old.BuiltIn && !old.IsDeleted && (string.IsNullOrWhiteSpace(old.Icon) || originalDocument);
                Assert.Equal(repair ? ExpectedMenuIcons.GetValueOrDefault(old.Code, old.Icon) : old.Icon, row.Icon);
                Assert.Equal((old.Title, old.SortNo, old.Revoked, old.IsDeleted, old.Version, old.UpdatedAt),
                    (row.Title, row.SortNo, row.Revoked, row.IsDeleted, row.Version, row.UpdatedAt));
            }
        }
        var home = db.Main.Rows<Menu>().Single(m => m.Code == "home");
        home.Icon = "CustomHome";
        db.Main.Save(home, home.Version);
        writes.Clear();
        startup.Initialize();
        Assert.Empty(writes);
        Assert.Equal("CustomHome", db.Main.Get<Menu>(home.Id).Icon);
    }
}
