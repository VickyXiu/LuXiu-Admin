using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task SystemLoginAndBoundCompaniesKeepAccountsAndActingAuditSeparate()
    {
        using var isolated = new Host();
        var root = new ApiTests(isolated);
        var member = new ApiTests(isolated);
        using var rootClient = root.api;
        using var memberClient = member.api;
        Assert.Empty((await member.Call("auth/tenants")).AsArray());
        await root.Login();
        var me = await root.Call("auth/me");
        Assert.True(me["isSuperAdmin"]!.GetValue<bool>());
        Assert.Equal("0", me["tenantId"]!.ToString());
        Assert.Equal(999, Number(me, "accountType"));
        Assert.Null(me["actingTenant"]);
        Assert.Null(me["isPlatform"]);
        var secondPassword = Guid.NewGuid().ToString("N") + "!a1";
        var shared = await root.CreateTenant(1, isolated.Password);
        var dedicated = await root.CreateTenant(2, secondPassword);
        var expected = new[] { Id(shared), Id(dedicated) }.Order();
        Assert.Equal(expected, (await member.Call("auth/tenants")).AsArray().Select(t => Id(t!)).Order());
        Assert.Equal(expected, (await root.Call("tenants"))["items"]!.AsArray().Select(t => Id(t!)).Order());
        var sharedCode = shared["code"]!.ToString();
        var boundCode = dedicated["code"]!.ToString();
        await member.Call("auth/login", new { tenantId = Id(shared), tenantCode = boundCode, account = "owner", password = secondPassword }, 403);
        await member.Call("auth/login", new { tenantCode = sharedCode, account = "owner", password = secondPassword }, 401);
        var chosen = await member.Call("auth/login", new { tenantCode = sharedCode, account = "owner", password = isolated.Password });
        Assert.Equal(Id(shared), chosen["user"]!["tenantId"]!.ToString());
        memberClient.DefaultRequestHeaders.Host = dedicated["host"]!.ToString().ToUpperInvariant() + ".";
        var brand = await member.Call("auth/tenant-branding?host=" + shared["host"]);
        Assert.True(brand["matched"]!.GetValue<bool>());
        Assert.False(brand["allowTenantSelect"]!.GetValue<bool>());
        Assert.Equal(Id(dedicated), brand["tenantId"]!.ToString());
        Assert.Equal(Id(dedicated), Id(Assert.Single((await member.Call("auth/tenants")).AsArray())!));
        foreach (var wrong in new object[]
        {
            new { account = "owner", password = isolated.Password, tenantId = Id(shared) },
            new { account = "owner", password = isolated.Password, tenantCode = sharedCode },
            new { account = isolated.SuperAccount, password = isolated.Password, tenantId = "0" }
        })
            Assert.Equal(ErrorCodes.TenantHostMismatch, (await member.Call("auth/login", wrong, 403))["code"]!.ToString());
        member.Token(await member.Call("auth/login", new { account = "owner", password = secondPassword }));
        var owner = await member.Call("auth/me");
        Assert.False(owner["isSuperAdmin"]!.GetValue<bool>());
        Assert.Equal(Id(dedicated), owner["tenantId"]!.ToString());
        Assert.Null(owner["actingTenant"]);
        Assert.NotEqual(chosen["user"]!["userId"]!.ToString(), owner["userId"]!.ToString());
        await member.Call("auth/change-tenant", new { tenantId = "0" }, 403);
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        foreach (var tenant in new[] { shared, dedicated })
        {
            var tenantId = Id(tenant);
            await root.Switch(tenantId);
            var acting = await root.Call("auth/me");
            Assert.True(acting["isSuperAdmin"]!.GetValue<bool>());
            Assert.Equal(999, Number(acting, "accountType"));
            Assert.Equal("0", acting["originTenantId"]!.ToString());
            Assert.Equal(tenantId, acting["tenantId"]!.ToString());
            Assert.Equal(tenantId, Id(acting["actingTenant"]!));
            Assert.Equal(tenant["name"]!.ToString(), acting["actingTenant"]!["name"]!.ToString());
            var target = db.For(long.Parse(tenantId));
            var entry = Assert.Single(target.Rows<AuditLog>().Where(x => x.Action == "CHANGE_TENANT" && x.StatusCode == 200).ToList());
            Assert.Equal(long.Parse(tenantId), entry.TenantId);
            Assert.Equal(entry.TenantId, entry.TargetTenantId);
            Assert.Equal(isolated.SuperAccount, entry.OperatorAccount);
            Assert.Equal(me["userId"]!.ToString(), entry.OperatorId.ToString());
            await root.Switch("0");
            Assert.Null((await root.Call("auth/me"))["actingTenant"]);
        }
    }
}
