using LuXiu.Core;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task WorkspacePreferencesArePartialNullableAndTenantScoped()
    {
        await Login();
        var tenant = Id(await CreateTenant(2));
        var other = Id(await CreateTenant());
        await Switch(tenant);
        const string path = "account/preferences";
        string[] fields = ["layoutMode", "tabStyle", "darkSidebar", "contentWidth", "tableDensity"];
        void AssertCleared(JsonNode result)
        {
            foreach (var key in fields)
            {
                Assert.True(result.AsObject().ContainsKey(key));
                Assert.Null(result[key]);
            }
        }
        AssertCleared(await Call(path));
        foreach (var (layoutMode, tabStyle, contentWidth, tableDensity) in new[]
            { ("SIDE", "CARD", "FLUID", "COMPACT"), ("TOP", "CHROME", "FIXED", "DEFAULT"), ("MIX", "PLAIN", "FIXED", "RELAXED") })
        {
            var input = new { layoutMode, tabStyle, contentWidth, tableDensity, darkSidebar = true };
            var saved = await Call(path, input, method: "PUT");
            foreach (var (key, value) in System.Text.Json.JsonSerializer.SerializeToNode(input)!.AsObject())
                Assert.True(JsonNode.DeepEquals(value, saved[key]));
            Assert.True(JsonNode.DeepEquals(saved, await Call(path)));
        }
        var partial = await Call(path, new { darkSidebar = false, theme = "sky" }, method: "PUT");
        Assert.False(partial["darkSidebar"]!.GetValue<bool>());
        Assert.Equal("MIX", partial["layoutMode"]!.ToString());
        foreach (var bad in new object[] { new { layoutMode = "side" }, new { tabStyle = "TABS" },
            new { contentWidth = "" }, new { tableDensity = " COMPACT" }, new { darkSidebar = 1 } })
            await Call(path, bad, 400, "PUT");
        await Switch(other);
        AssertCleared(await Call(path));
        await Switch(tenant);
        Assert.True(JsonNode.DeepEquals(partial, await Call(path)));
        var clear = new JsonObject();
        foreach (var key in fields) clear[key] = null;
        AssertCleared(await Call(path, clear, method: "PUT"));
        var cleared = await Call(path);
        AssertCleared(cleared);
        Assert.Equal("sky", cleared["theme"]!.ToString());
    }

    [Fact]
    public async Task WorkspaceUnlockKeepsTokensAndSharesLoginLimits()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        const string path = "account/verify-password";
        var input = new { password = isolated.Password };
        await probe.Call(path, input, 401);
        var login = await probe.Call("auth/login", new { account = isolated.SuperAccount, input.password });
        probe.Token(login);
        var sessions = $"users/{login["user"]!["userId"]}/sessions";
        async Task<string> OnlySession()
        {
            var session = Assert.Single((await probe.Call(sessions)).AsArray())!;
            Assert.True(session["isCurrent"]!.GetValue<bool>());
            return session["sid"]!.ToString();
        }
        var sid = await OnlySession();
        await probe.Call(path, new { }, 400);
        var wrong = new { password = "wrong" };
        Assert.Equal(ErrorCodes.CurrentPasswordInvalid, (await probe.Call(path, wrong, 400))["code"]!.ToString());
        Assert.True((await probe.Call(path, input)).GetValue<bool>());
        Assert.Equal(sid, await OnlySession());
        var refresh = await probe.Call("auth/refresh", new { refreshToken = RefreshKey(login) });
        probe.Token(refresh);
        Assert.Equal(sid, await OnlySession());
        await probe.OverridePolicy("login.maxAttempts", "2");
        await probe.Call(path, wrong, 400);
        Assert.Equal(ErrorCodes.AccountLocked, (await probe.Call(path, wrong, 423))["code"]!.ToString());
        await probe.Call("auth/login", new { account = isolated.SuperAccount, input.password }, 423);
    }

    [Fact]
    public async Task WorkspaceUnlockChecksOriginAfterSwitchAndHonorsWait()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        await probe.Login();
        await probe.OverridePolicy("auth.wait_threshold", "1");
        var tenant = await probe.CreateTenant(2, Guid.NewGuid().ToString("N") + "!a1");
        await probe.Switch(Id(tenant));
        const string path = "account/verify-password";
        Assert.True((await probe.Call(path, new { password = isolated.Password })).GetValue<bool>());
        Assert.Equal(ErrorCodes.LoginWait, (await probe.Call(path, new { password = "wrong" }, 429))["code"]!.ToString());
        await probe.Call(path, new { password = isolated.Password }, 429);
    }

    [Fact]
    public async Task WorkspaceMenuTabFlagsAreRequiredAndRoundTrip()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.CheckWorkspaceMenuTabFlagsAreRequiredAndRoundTrip();
    }

    private async Task CheckWorkspaceMenuTabFlagsAreRequiredAndRoundTrip()
    {
        await NewOwner();
        await Call("menus", status: 403);
        await Login();
        async Task<JsonNode> Route(string code) => Flatten(await Call("menus/my")).Single(m => m["code"]!.ToString() == code);
        var home = await Route("home");
        Assert.True(home["keepAlive"]!.GetValue<bool>() && home["affixTab"]!.GetValue<bool>());
        var row = await Call("menus/" + Id(home));
        row["keepAlive"] = false;
        row["affixTab"] = false;
        await Call("menus/" + Id(home), row, method: "PUT");
        var changed = await Route("home");
        Assert.False(changed["keepAlive"]!.GetValue<bool>());
        Assert.False(changed["affixTab"]!.GetValue<bool>());
        var input = new JsonObject { ["code"] = "workspace", ["parentId"] = 0, ["title"] = "Workspace",
            ["superAdminOnly"] = false, ["menuType"] = "ROUTE", ["routePath"] = "/workspace",
            ["visible"] = true, ["sortNo"] = 0, ["status"] = 1 };
        await Call("menus", input, 400);
        input["keepAlive"] = true;
        await Call("menus", input, 400);
        input["affixTab"] = false;
        var created = await Call("menus", input, 201);
        Assert.True(created["keepAlive"]!.GetValue<bool>());
        Assert.False(created["affixTab"]!.GetValue<bool>());
        created["keepAlive"] = false;
        created["affixTab"] = true;
        await Call("menus/" + Id(created), created, method: "PUT");
        var listed = (await Call("menus?keyword=workspace"))["items"]!.AsArray().Single(m => Id(m!) == Id(created))!;
        Assert.False(listed["keepAlive"]!.GetValue<bool>());
        Assert.True(listed["affixTab"]!.GetValue<bool>());
        Assert.True((await Route("workspace"))["affixTab"]!.GetValue<bool>());
    }
}
