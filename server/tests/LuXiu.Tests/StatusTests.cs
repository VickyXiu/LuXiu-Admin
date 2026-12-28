using LuXiu.Core;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private async Task ToggleStatus(string resource, JsonNode row, Func<Task>? whileDisabled = null)
    {
        var path = $"{resource}/{Id(row)}/status";
        var version = Number(row, "version");
        await Call(path, new { version }, 400, "PUT");
        await Call(path, new { status = 2 }, 400, "PUT");
        await Call(path, new { status = 3, version }, 400, "PUT");
        var disabled = await Call(path, new { status = 2, version }, method: "PUT");
        Assert.Equal(2, Number(disabled, "status"));
        Assert.Equal(version + 1, Number(disabled, "version"));
        await Call(path, new { status = 1, version }, 409, "PUT");
        if (whileDisabled != null) await whileDisabled();
        var enabled = await Call(path, new { status = 1, version = version + 1 }, method: "PUT");
        Assert.Equal(1, Number(enabled, "status"));
        Assert.Equal(version + 2, Number(enabled, "version"));
        var logs = (await Call($"audit/logs?requestPath={path}&success=true"))["items"]!.AsArray();
        Assert.Contains(logs, log => log!["changesJson"]?.ToString().Contains("status") == true);
    }

    [Fact]
    public async Task PackageStatusRequiresPlatformAndVersion()
    {
        await Login();
        var tree = Flatten(await Call("tenant-packages/grantable-menus"));
        var menu = Id(tree.First(m => m["permissionCode"]?.ToString() == "user.view"));
        var package = await Call("tenant-packages", new { status = 1, code = "toggle", name = "Toggle", menuIds = new[] { menu } }, 201);
        await ToggleStatus("tenant-packages", package);
        await Switch(Id(await CreateTenant()));
        await Call($"tenant-packages/{Id(package)}/status", new { status = 2, version = 2 }, 403, "PUT");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OrganizationStatusAndAccountSessionRevocation(int kind)
    {
        var tenant = await NewOwner(kind);
        var tenantId = Id(tenant);
        var owner = api.DefaultRequestHeaders.Authorization;
        var me = (await Call("auth/me"))["userId"]!.ToString();
        var off = new { status = 2, version = 0 };
        await Call($"users/{me}/status", off, 403, "PUT");
        var root = Assert.Single((await Call("orgs/tree")).AsArray())!;
        Assert.Equal(ErrorCodes.OrgRootProtected, (await Call($"orgs/{Id(root)}/status", off, 409, "PUT"))["code"]!.ToString());
        var org = await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, parentId = Id(root), code = "sales", name = "Sales" }, 201);
        await ToggleStatus("orgs", org);
        var child = await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, parentId = Id(org), code = "local", name = "Local" }, 201);
        await Call($"orgs/{Id(org)}/status", new { status = 2, version = 2 }, 409, "PUT");
        var pos = await Call("positions", new { sortNo = 0, status = 1, code = "lead", name = "Lead" }, 201);
        await ToggleStatus("positions", pos);
        var role = await Call("roles", new { sortNo = 0, status = 1, code = "sales", name = "Sales team", dataScope = 1, permissionCodes = new[] { "user.manage" } }, 201);
        await ToggleStatus("roles", role);
        var employee = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, account = "worker", realName = "Worker", orgId = Id(child),
            posId = Id(pos), roleIds = new[] { Id(role) }, initialPassword = host.Password }, 201);
        var userId = Id(employee);
        await Call($"orgs/{Id(child)}/status", off, 409, "PUT");
        var detail = await Call("users/" + userId);
        var item = Assert.Single((await Call("users?keyword=worker"))["items"]!.AsArray())!;
        foreach (var user in new[] { detail, item })
        {
            Assert.Equal(Id(role), user["roleIds"]![0]!.ToString());
            Assert.Equal("Sales team", user["roleNames"]![0]!.ToString());
        }

        var edits = (await Call("audit/logs?requestPath=users&success=true"))["items"]!.AsArray();
        var log = edits.First(e => e!["changesJson"]?.ToString().Contains(userId) == true)!;
        var changes = JsonNode.Parse((await Call("audit/logs/" + Id(log)))["changesJson"]!.ToString())!.AsArray();
        var change = changes.Single(c => c!["field"]!.ToString() == "orgId")!;
        Assert.Equal(Id(child), change["after"]!.ToString());
        Assert.Equal("Local", change["afterLabel"]!.ToString());
        Assert.Contains(changes, c => c!["field"]!.ToString() == "posId" && c["afterLabel"]!.ToString() == "Lead");
        Assert.Equal("Worker", change["entityLabel"]!.ToString());

        var login = await Call("auth/login", new { tenantId, account = "worker", password = host.Password });
        Token(login);
        foreach (var protectedId in new[] { userId, me })
        {
            var blocked = await Call($"users/{protectedId}/status", off, 403, "PUT");
            Assert.Equal(ErrorCodes.UserProtected, blocked["code"]!.ToString());
        }
        await Call($"positions/{Id(pos)}/status", off, 403, "PUT");
        api.DefaultRequestHeaders.Authorization = owner;
        await ToggleStatus("users", detail, async () =>
        {
            Token(login);
            await Call("auth/me", status: 401);
            await Call("auth/refresh", new { refreshToken = login["refreshToken"]!.ToString() }, 401);
            api.DefaultRequestHeaders.Authorization = owner;
        });
        Token(login);
        await Call("auth/me", status: 401);
    }
}
