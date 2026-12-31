using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task BrandingScopeVersionAndPublicLogo()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        await probe.Login();
        const string path = "site-settings";
        var original = await probe.Call(path);
        var system = await probe.Call(path, new { title = "Platform", version = Number(original, "version") }, method: "PUT");
        Assert.Equal("Platform", (await probe.Call("auth/tenant-branding"))["title"]!.ToString());
        var token = probe.api.DefaultRequestHeaders.Authorization;
        var tenant = await probe.CreateTenant(2, isolated.Password);
        probe.Token(await probe.Call("auth/login", new { tenantId = Id(tenant), account = "owner", password = isolated.Password }));
        var owner = probe.api.DefaultRequestHeaders.Authorization;
        await probe.Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await probe.CreatePosition(), account = "limited", realName = "Limited", initialPassword = isolated.Password }, 201);
        probe.Token(await probe.Call("auth/login", new { tenantId = Id(tenant), account = "limited", password = isolated.Password }));
        await probe.Call(path, status: 403);
        await probe.Call(path, system, 403, "PUT");
        probe.api.DefaultRequestHeaders.Authorization = owner;
        var before = await probe.Call(path);
        var version = Number(before, "version");
        var image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        async Task<JsonNode> Upload(string name, byte[] content, int status, string endpoint = "logo")
        {
            using var form = new MultipartFormDataContent();
            var data = new ByteArrayContent(content);
            data.Headers.ContentType = new("image/png");
            form.Add(data, "file", name);
            using var response = await probe.api.PostAsync(path + "/" + endpoint, form);
            Assert.Equal(status, (int)response.StatusCode);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        }
        await Upload("logo.svg", image, 400);
        await Upload("logo.png", new byte[16], 400);
        await Upload("logo.png", image[..40], 400);
        var logo = (await Upload("logo.png", image, 201))["data"]!["logo"]!.ToString();
        using var anonymous = isolated.CreateClient();
        Assert.Equal(image, await anonymous.GetByteArrayAsync(logo));
        await probe.Call(path, new { version, logo = "javascript:alert(1)" }, 400, "PUT");
        const string endpoint = "login-background";
        await Upload("invalid.png", new byte[20], 400, endpoint);
        await Upload("invalid.svg", image, 400, endpoint);
        var large = new byte[5 * 1024 * 1024 + 1];
        image.CopyTo(large, 0);
        await Upload("large.png", large, 400, endpoint);
        var background = (await Upload("cover.png", large[..^1], 201, endpoint))["data"]!["loginBackground"]!.ToString();
        Assert.Equal(large[..^1], await anonymous.GetByteArrayAsync(background));
        using var spoof = await anonymous.GetAsync(background.Replace(endpoint, "logo"));
        Assert.Equal(404, (int)spoof.StatusCode);
        await probe.Call(path, new { version, loginBackground = background + "/.." }, 400, "PUT");
        await probe.Call(path, new { version, loginBackground = logo.Replace("/logo/", "/login-background/") }, 400, "PUT");
        var input = new { version, loginBackground = background, title = "Agency", viceTitle = "News", logo, watermark = "Private", copyright = "Agency", icp = "Registration" };
        var saved = await probe.Call(path, input, method: "PUT");
        Assert.Equal(version + 1, Number(saved, "version"));
        await probe.Call(path, input, 409, "PUT");
        Assert.Equal("Agency", (await probe.Call("auth/me"))["tenant"]!["title"]!.ToString());
        Assert.Equal(logo, (await probe.Call("auth/tenant-branding?host=" + tenant["host"]))["logo"]!.ToString());
        Assert.Equal(background, (await probe.Call(path))["loginBackground"]!.ToString());
        Assert.Equal(background, (await probe.Call("auth/me"))["tenant"]!["loginBackground"]!.ToString());
        var brand = "auth/tenant-branding?host=" + tenant["host"];
        Assert.Equal(background, (await probe.Call(brand))["loginBackground"]!.ToString());
        var ownerToken = probe.api.DefaultRequestHeaders.Authorization;
        probe.api.DefaultRequestHeaders.Authorization = token;
        await probe.Call(path, new { version = Number(system, "version"), loginBackground = background }, 400, "PUT");
        probe.api.DefaultRequestHeaders.Authorization = ownerToken;
        saved["loginBackground"] = null;
        saved = await probe.Call(path, saved, method: "PUT");
        Assert.Null(saved["loginBackground"]);
        Assert.Null((await probe.Call(brand))["loginBackground"]);
        var role = await probe.Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "reader", name = "Reader", permissionCodes = new[] { "settings.view" } }, 201);
        await probe.Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await probe.CreatePosition(), account = "reader", realName = "Reader", initialPassword = isolated.Password, roleIds = new[] { Id(role) } }, 201);
        probe.Token(await probe.Call("auth/login", new { tenantId = Id(tenant), account = "reader", password = isolated.Password }));
        Assert.True(JsonNode.DeepEquals(saved, await probe.Call(path)));
        await probe.Call(path, saved, 403, "PUT");
        Assert.Contains(Flatten(await probe.Call("menus/my")), m => m["code"]!.ToString() == "site-settings");
    }

    [Fact]
    public async Task AffiliationLeaderAudienceAndMerge()
    {
        var tenant = await NewOwner();
        var root = Id(Assert.Single((await Call("orgs/tree")).AsArray())!);
        async Task<string> Unit(string code) => Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code, name = code, parentId = root }, 201));
        var disabled = Id(await Call("orgs", new { orgType = "301", sortNo = 0, code = "OFF", name = "Disabled", parentId = root, status = 2 }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "badlink", realName = "Invalid", orgId = root, extraOrgIds = new[] { disabled } }, 400);
        var branch = await Unit("BRANCH");
        var target = await Unit("TARGET");
        var posId = await CreatePosition();
        var uid = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "alice", realName = "Alice", orgId = root,
            initialPassword = host.Password, extraOrgIds = new[] { branch, root, branch } }, 201));
        var employee = await Call("users/" + uid);
        Assert.Equal(branch, Assert.Single(employee["extraOrgIds"]!.AsArray())!.ToString());
        Assert.Equal("BRANCH", Assert.Single(employee["extraOrgNames"]!.AsArray())!.ToString());
        Assert.Equal(uid, Id(Assert.Single((await Call("users?orgId=" + branch))["items"]!.AsArray())!));
        Assert.Contains((await Call("users/options")).AsArray(), x => Id(x!) == uid && x!["name"]!.ToString() == "Alice");
        await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "BAD", name = "Bad", leaderUserId = "123" }, 404);
        var org = await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "ORG", name = "Leadership", leaderUserId = uid, leaderName = "Ignored" }, 201);
        Assert.Equal("Alice", org["leaderName"]!.ToString());
        Assert.Equal(uid, (await Call("orgs/" + Id(org)))["leaderUserId"]!.ToString());
        await Call("orgs/" + branch, status: 409, method: "DELETE");
        await OverridePolicy("org.merge_notice_audience", "MOVE");
        await OverridePolicy("notice.receipt_mode", "MANUAL");
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Branch", content = "Update", audienceType = "ORG",
            audienceIds = new[] { branch } }, 201);
        await Call("notices/" + Id(draft) + "/publish", Revision(draft));
        var owner = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId = Id(tenant), account = "alice", password = host.Password }));
        Assert.Equal(1, Number(await Call("notices/mine"), "total"));
        await Call("site-settings", status: 403);
        await Call("users/options", status: 403);
        api.DefaultRequestHeaders.Authorization = owner;
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "bob", realName = "Bob", orgId = root, extraOrgIds = new[] { branch, target } }, 201);
        await Call("orgs/" + branch + "/merge", new { targetOrgId = target, version = 0 });
        Assert.Equal(target, Assert.Single((await Call("users/" + uid))["extraOrgIds"]!.AsArray())!.ToString());
        Assert.Equal(2, Number(await Call("users?orgId=" + target), "total"));
        var cleared = await Call("users/" + uid, new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "alice", realName = "Alice", orgId = root,
            extraOrgIds = Array.Empty<string>() }, method: "PUT");
        Assert.Empty(cleared["extraOrgIds"]!.AsArray());
        Assert.Equal(1, Number(await Call("users?orgId=" + target), "total"));
    }

    [Fact]
    public async Task PreferencesFollowTenantAndValidate()
    {
        await Login();
        var a = Id(await CreateTenant());
        var b = Id(await CreateTenant(2));
        const string path = "account/preferences";
        await Switch(a);
        var input = new { theme = "celadon", mode = "dark", sidebarCollapsed = true, language = "en-US", extraJson = "{}" };
        var first = await Call(path, input, method: "PUT");
        Assert.Equal("celadon", first["theme"]!.ToString());
        Assert.True(JsonNode.DeepEquals(first, await Call(path)));
        foreach (var value in new object[] { new { theme = "teal" }, new { mode = "unknown" }, new { language = "bad" },
            new { extraJson = "[]" }, new { extraJson = "{" }, new { extraJson = new string(' ', 2000) + "{}" } })
            await Call(path, value, 400, "PUT");
        foreach (var theme in new[] { "red", "amber", "yellow", "green", "sky", "purple", "celadon" })
            Assert.Equal(theme, (await Call(path, new { theme }, method: "PUT"))["theme"]!.ToString());
        await Switch(b);
        Assert.Equal("", (await Call(path))["theme"]!.ToString());
        await Call(path, new { theme = "amber" }, method: "PUT");
        await Switch(a);
        Assert.True(JsonNode.DeepEquals(first, await Call(path)));
        await NewOwner();
        await Call(path, input, method: "PUT");
        Assert.Equal("en-US", (await Call("account/language"))["code"]!.ToString());
        await Call("account/language", new { code = "zh-CN" }, method: "PUT");
        Assert.Equal("zh-CN", (await Call(path))["language"]!.ToString());
    }
}
