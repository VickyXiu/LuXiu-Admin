using LuXiu.Core;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class RecordingRenderer : ICaptchaRenderer
{
    public string LastCode { get; private set; } = "";
    public string Render(string code, bool animated)
    {
        LastCode = code;
        return new CaptchaRenderer().Render(code, animated);
    }
}

public sealed class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Offset;
}

public partial class ApiTests
{
    private static string RefreshKey(JsonNode node) => node["refreshToken"]!.GetValue<string>();

    [Theory]
    [InlineData("en-US")]
    [InlineData("zh-CN")]
    public async Task CaptchaConsumptionAndLocalizedErrors(string language)
    {
        var clock = new TestClock();
        var renderer = new RecordingRenderer();
        using var fresh = new Host { Password = host.Password, UseDefaultCaptcha = true };
        using var factory = fresh.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ParameterSeed:AuthSessionIdleMinutes", "240");
            builder.ConfigureServices(s =>
            {
                s.AddSingleton<ICaptchaRenderer>(renderer);
                s.AddSingleton<TimeProvider>(clock);
            });
        });
        using var client = factory.CreateClient();
        client.BaseAddress = api.BaseAddress;
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        async Task<JsonNode> Post(string url, object body, int status, string? code = null)
        {
            using var result = await client.PostAsJsonAsync(url, body);
            Assert.Equal(status, (int)result.StatusCode);
            var response = (await result.Content.ReadFromJsonAsync<JsonNode>())!;
            if (code == null) return response["data"]!;
            Assert.Equal(code, response["code"]!.ToString());
            var entry = LuXiu.Core.ErrorCatalog.All[code];
            Assert.Equal(language == "zh-CN" ?
                entry.Chinese : entry.English, response["message"]!.ToString());
            return response;
        }
        Host.SetParameter(factory.Services, "captcha.mode", "ANIMATED");
        async Task<string> Image()
        {
            var result = (await client.GetFromJsonAsync<JsonNode>("auth/captcha"))!["data"]!;
            Assert.Equal(120, result["expiresIn"]!.GetValue<int>());
            Assert.Equal(4, renderer.LastCode.Length);
            Assert.Equal("ANIMATED", result["mode"]!.ToString());
            var data = result["imageBase64"]!.GetValue<string>();
            Assert.StartsWith("data:image/gif;base64,", data);
            var image = Convert.FromBase64String(data.Split(',')[1]);
            using var codec = SkiaSharp.SKCodec.Create(new MemoryStream(image));
            Assert.True(codec.FrameCount > 1);
            using var bitmap = SkiaSharp.SKBitmap.Decode(image);
            Assert.NotNull(bitmap);
            Assert.True(bitmap.Pixels.Distinct().Count() > 3);
            Assert.DoesNotContain(renderer.LastCode, Encoding.UTF8.GetString(image));
            return result["captchaId"]!.ToString();
        }
        object Input(string? captchaId, string? captchaCode) =>
            new { account = host.SuperAccount, password = host.Password, captchaId, captchaCode };

        Assert.False((await Call("auth/tenant-branding"))["captchaEnabled"]!.GetValue<bool>());
        Assert.True((await client.GetFromJsonAsync<JsonNode>("auth/tenant-branding"))!["data"]!["captchaEnabled"]!.GetValue<bool>());
        await Post("auth/login", Input(null, null), 400, "CAPTCHA_REQUIRED");
        var id = await Image();
        await Post("auth/login", Input(id, "wrong"), 400, "CAPTCHA_INVALID");
        await Post("auth/login", Input(id, renderer.LastCode), 400, "CAPTCHA_EXPIRED");
        id = await Image();
        // Redis 使用自己的时钟。先断言实际有效期，再仅缩短本用例独占键的剩余时间。
        if (factory.Services.GetService<StackExchange.Redis.IConnectionMultiplexer>() is { } redis)
        {
            var cfg = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
            var prefix = cfg["Redis:Namespace"]!;
            Assert.StartsWith("luxiu:isolated:", prefix);
            var key = prefix + ":" + LuXiu.Core.Store.System + ":captcha:" + id;
            var db = redis.GetDatabase();
            var remaining = await db.KeyTimeToLiveAsync(key);
            Assert.InRange(remaining!.Value.TotalSeconds, 110, 120);
            Assert.True(await db.KeyExpireAsync(key, TimeSpan.FromMilliseconds(50)));
            await Task.Delay(100);
        }
        clock.Offset = TimeSpan.FromSeconds(121);
        await Post("auth/login", Input(id, renderer.LastCode), 400, "CAPTCHA_EXPIRED");
        id = await Image();
        var ticket = await Post("auth/login", Input(id, renderer.LastCode.ToLowerInvariant()), 200);
        await Post("auth/login", Input(id, renderer.LastCode), 400, "CAPTCHA_EXPIRED");
        await Post("auth/refresh", new { }, 400, "REFRESH_TOKEN_REQUIRED");
        await Post("auth/refresh", new { refreshToken = "invalid" }, 401, "REFRESH_TOKEN_INVALID");
        clock.Offset += TimeSpan.FromHours(3);
        var rotated = await Post("auth/refresh", new { refreshToken = RefreshKey(ticket) }, 200);
        clock.Offset += TimeSpan.FromDays(8);
        await Post("auth/refresh", new { refreshToken = RefreshKey(rotated) }, 401, "REFRESH_TOKEN_EXPIRED");
    }

    private Task<JsonNode> Refresh(JsonNode ticket, int status = 200) =>
        Call("auth/refresh", new { refreshToken = RefreshKey(ticket) }, status);

    private Task<JsonNode> SignIn() => Call("auth/login", new { account = host.SuperAccount, password = host.Password });

    [Fact]
    public async Task SessionsAreUnlimitedUntilExplicitlyCapped()
    {
        var tenantId = Id(await NewOwner());
        var login = new { tenantId, account = "owner", password = host.Password };
        var rows = (await Call("parameters?keyword=auth.session_limit"))["items"]!.AsArray();
        var limit = rows.Single(row => row!["code"]!.ToString() == "auth.session_limit")!;
        Assert.Equal("0", limit["defaultValue"]!.ToString());

        var first = await Call("auth/login", login);
        await Call("auth/me");
        Token(first);
        var second = await Call("auth/login", login);
        async Task<string> CurrentSession()
        {
            var online = (await Call("ops/online-users"))["items"]!.AsArray();
            Assert.Equal(3, online.Count);
            return online.Single(row => row!["isCurrent"]!.GetValue<bool>())!["sid"]!.ToString();
        }
        var firstSid = await CurrentSession();
        Token(second);
        Assert.NotEqual(firstSid, await CurrentSession());

        await OverridePolicy("auth.session_limit", "1");
        var latest = await Call("auth/login", login);
        await Call("auth/me", status: 401);
        await Refresh(first, 401);
        Token(latest);
        await Call("auth/me");
    }

    private async Task<JsonNode> LoginFrom(string tenantId, string? ip)
    {
        using var client = new HttpClient(host.Server.CreateHandler(context =>
            context.Connection.RemoteIpAddress = ip == null ? null : IPAddress.Parse(ip))) { BaseAddress = api.BaseAddress };
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.9");
        using var response = await client.PostAsJsonAsync("auth/login", new { tenantId, account = "owner", password = host.Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonNode>())!["data"]!;
    }

    [Theory]
    [InlineData(1, "10.24.38.57", "10.24.*.*")]
    [InlineData(2, "fd42:9::6", "****")]
    [InlineData(1, null, "")]
    public async Task OnlineSessionsMaskLoginIpAcrossRefreshAndRevealOnlyWithAudit(int kind, string? address, string masked)
    {
        await Login();
        var tenantId = Id(await CreateTenant(kind, host.Password));
        var login = await LoginFrom(tenantId, address);
        Token(await Refresh(login));

        var listed = Assert.Single((await Call("ops/online-users"))["items"]!.AsArray())!;
        var detail = await Call($"ops/online-users/{listed["sid"]}");
        var account = Assert.Single((await Call($"users/{listed["userId"]}/sessions")).AsArray())!;
        var department = Assert.Single((await Call("users/sessions"))["items"]!.AsArray())!;
        foreach (var row in new[] { listed, detail, account, department })
        {
            Assert.Equal(listed["sid"]!.ToString(), row["sid"]!.ToString());
            Assert.Equal(masked, row["ip"]?.ToString() ?? "");
            Assert.DoesNotContain("203.0.113.9", row.ToJsonString());
            if (address != null) Assert.DoesNotContain(address, row.ToJsonString());
        }

        var sid = listed["sid"]!.ToString();
        using var reveal = await api.PostAsync($"ops/online-users/{sid}/reveal-ip", null);
        Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
        Assert.True(reveal.Headers.CacheControl?.NoStore);
        var response = (await reveal.Content.ReadFromJsonAsync<JsonNode>())!;
        Assert.Equal(address ?? "", response["data"]!["ip"]!.ToString());
        Assert.Equal(masked, (await Call($"ops/online-users/{sid}"))["ip"]?.ToString() ?? "");

        var logs = await Call($"audit/logs?traceId={response["traceId"]}&logType=OPERATION");
        var log = Assert.Single(logs["items"]!.AsArray())!;
        Assert.Equal("REVEALIP", log["action"]!.ToString());
        Assert.Equal(tenantId, log["tenantId"]!.ToString());
        Assert.Equal("POST", log["httpMethod"]!.ToString());
        Assert.Equal(200, Number(log, "statusCode"));
        Assert.EndsWith("ops/online-users/{sid}/reveal-ip", log["requestPath"]!.ToString());
        Assert.DoesNotContain(sid, log.ToJsonString());
        if (address != null) Assert.DoesNotContain(address, log.ToJsonString());
    }

    [Fact]
    public async Task OnlineIpDisclosureRequiresPermissionAndAnActiveSessionInTheCurrentTenant()
    {
        var tenantId = Id(await NewOwner());
        var owner = api.DefaultRequestHeaders.Authorization;
        Token(await LoginFrom(tenantId, "10.77.35.8"));
        var sid = (await Call("ops/online-users"))["items"]!.AsArray().Single(s => s!["isCurrent"]!.GetValue<bool>())!["sid"]!.ToString();
        var path = $"ops/online-users/{sid}/reveal-ip";

        var roleId = Id(await Call("roles", new { code = "monitor", name = "Monitor", dataScope = 1, status = 1, sortNo = 0,
            permissionCodes = new[] { "ops.view", "audit.view" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0,
            posId = await CreatePosition(), account = "monitor", realName = "Monitor", roleIds = new[] { roleId },
            initialPassword = host.Password }, 201);
        api.DefaultRequestHeaders.Authorization = null;
        await Call(path, status: 401, method: "POST");
        Token(await Call("auth/login", new { tenantId, account = "monitor", password = host.Password }));
        Assert.Equal("10.77.*.*", (await Call($"ops/online-users/{sid}"))["ip"]!.ToString());
        await Call(path, status: 403, method: "POST");

        await NewOwner(2);
        await Call(path, status: 404, method: "POST");
        api.DefaultRequestHeaders.Authorization = owner;
        Assert.Equal("10.77.35.8", (await Call(path, method: "POST"))["ip"]!.ToString());
        await Call($"ops/online-users/{sid}/kick", method: "POST");
        await Call(path, status: 404, method: "POST");
    }

    [Fact]
    public async Task RefreshRotationAndReplay()
    {
        var initial = await SignIn();
        var rotated = await Refresh(initial);
        Assert.NotEqual(RefreshKey(initial), RefreshKey(rotated));
        Assert.NotEqual(initial["accessToken"]!.ToString(), rotated["accessToken"]!.ToString());
        Assert.Equal(604800, rotated["refreshExpiresIn"]!.GetValue<int>());
        Token(rotated);
        await Call("auth/me");
        await Refresh(initial, 401);
        await Call("auth/me", status: 401);
        await Refresh(rotated, 401);
    }

    [Fact]
    public async Task ConcurrentRefreshHasOneWinnerAndRevokesTheFamily()
    {
        var original = await SignIn();
        var requests = Enumerable.Range(0, 2).Select(_ =>
            api.PostAsJsonAsync("auth/refresh", new { refreshToken = RefreshKey(original) }));
        var responses = await Task.WhenAll(requests);
        Assert.Equal(new[] { 200, 401 }, responses.Select(r => (int)r.StatusCode).Order());
        Token((await responses.Single(r => r.IsSuccessStatusCode).Content.ReadFromJsonAsync<JsonNode>())!["data"]!);
        await Call("auth/me", status: 401);
    }

    [Fact]
    public async Task TenantSwitchAndLogoutInvalidateOldTicketsOnly()
    {
        var first = await SignIn();
        Token(first);
        var tenantId = Id(await CreateTenant(2));
        var switched = await Call("auth/change-tenant", new { tenantId });
        await Refresh(first, 401);
        var rotated = await Refresh(switched);
        Token(rotated);
        Assert.Equal(tenantId, Id((await Call("auth/me"))["tenant"]!));
        await Call("auth/logout", new { });
        await Refresh(rotated, 401);
    }

    [Fact]
    public async Task PasswordChangeAndSuspensionEndRenewal()
    {
        var administrator = await SignIn();
        Token(administrator);
        var t = await CreateTenant();
        var tenantId = Id(t);
        var issued = await Call("auth/login", new { account = "owner", password = t["initialPassword"]!.ToString(), tenantId });
        Token(issued);
        var next = await Call("account/password", new { newPassword = host.Password }, method: "PUT");
        await Refresh(issued, 401);
        var active = await Refresh(next);
        Token(administrator);
        var tenantPath = "tenants/" + tenantId;
        await Call(tenantPath + "/status", new { status = 2, version = 0 }, method: "PUT");
        await Call(tenantPath + "/status", new { status = 1, version = 1 }, method: "PUT");
        await Refresh(active, 401);
        var login = await Call("auth/login", new { account = "owner", password = host.Password, tenantId });
        await Call(tenantPath + "/expire-time", new { expireTime = DateTimeOffset.UtcNow.AddDays(-1), version = 2 }, method: "PUT");
        await Refresh(login, 401);
    }

    [Fact]
    public async Task DisabledUserCannotRefresh()
    {
        await Login();
        var tenantId = Id(await CreateTenant());
        await Switch(tenantId);
        var user = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "clerk", realName = "Clerk", initialPassword = host.Password }, 201);
        var login = await Call("auth/login", new { account = "clerk", password = host.Password, tenantId });
        await Call("users/" + Id(user), new { employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = user["posId"], account = "clerk", realName = "Clerk", status = 2, version = 0 }, method: "PUT");
        await Refresh(login, 401);
    }
}
