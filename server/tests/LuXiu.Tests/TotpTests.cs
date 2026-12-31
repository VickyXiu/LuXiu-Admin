using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;
using Xunit;

public partial class ApiTests
{
    private const string TotpUrl = "account/totp";
    private const string VerifyTotpUrl = "auth/login/verify-totp";

    private async Task<Totp> EnrollForExternalSignIn(TestClock clock)
    {
        var setup = await Call(TotpUrl + "/setup", new { });
        var otp = new Totp(Base32Encoding.ToBytes(setup["secret"]!.ToString()));
        await Call(TotpUrl + "/enable", new { currentPassword = host.Password, code = otp.ComputeTotp(clock.GetUtcNow().UtcDateTime) });
        return otp;
    }

    private async Task CompleteExternalTotp(JsonNode challenge, Totp otp, TestClock clock)
    {
        Assert.True(challenge["requiresTwoFactor"]!.GetValue<bool>());
        Assert.Null(challenge["accessToken"]);
        Assert.Null(challenge["refreshToken"]);
        Assert.Null(challenge["user"]);
        clock.Offset += TimeSpan.FromSeconds(30);
        var login = await Call(VerifyTotpUrl, new { twoFactorToken = challenge["twoFactorToken"]!.ToString(),
            code = otp.ComputeTotp(clock.GetUtcNow().UtcDateTime) });
        Token(login);
        Assert.True((await Call(TotpUrl))["enabled"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TotpEnrollmentIsSessionBoundAndOnlyOneConcurrentCodeCanWin()
    {
        var clock = new TestClock();
        using var isolated = new Host { TestServices = s => s.AddSingleton<TimeProvider>(clock) };
        var root = new ApiTests(isolated);
        var other = new ApiTests(isolated);
        using var admin = root.api;
        using var client = other.api;
        await root.Login();
        await other.Login();
        var setup = await root.Call(TotpUrl + "/setup", new { });
        var generator = new Totp(Base32Encoding.ToBytes(setup["secret"]!.ToString()));
        var proof = new { currentPassword = isolated.Password, code = generator.ComputeTotp(clock.GetUtcNow().UtcDateTime) };
        var denied = await other.Call(TotpUrl + "/enable", proof, 400);
        Assert.Equal("TOTP_SETUP_EXPIRED", denied["details"]!["reason"]!.ToString());
        Assert.True((await root.Call(TotpUrl + "/enable", proof))["enabled"]!.GetValue<bool>());
        var login = new { account = isolated.SuperAccount, password = isolated.Password };
        client.DefaultRequestHeaders.Authorization = null;
        var first = (await other.Call("auth/login", login))["twoFactorToken"]!.ToString();
        var second = (await other.Call("auth/login", login))["twoFactorToken"]!.ToString();
        clock.Offset = TimeSpan.FromSeconds(30);
        var answer = generator.ComputeTotp(clock.GetUtcNow().UtcDateTime);
        async Task<HttpStatusCode> VerifyCode(string token)
        {
            using var response = await client.PostAsJsonAsync(VerifyTotpUrl, new { twoFactorToken = token, code = answer });
            return response.StatusCode;
        }
        var responses = await Task.WhenAll(VerifyCode(first), VerifyCode(second));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest }, responses.Order());
        Assert.Equal(HttpStatusCode.Unauthorized, await VerifyCode(first));
        Assert.Equal(HttpStatusCode.Unauthorized, await VerifyCode(second));
        // 重新签发一次性凭证不应重置同一用户的动态口令尝试额度。
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.BadRequest, await VerifyCode((await other.Call("auth/login", login))["twoFactorToken"]!.ToString()));
        Assert.Equal(HttpStatusCode.TooManyRequests, await VerifyCode((await other.Call("auth/login", login))["twoFactorToken"]!.ToString()));
    }

    [Fact]
    public async Task TotpSetupVerifiesSelfAndProtectsLoginThroughDisable()
    {
        var clock = new TestClock();
        using var isolated = new Host { TestServices = services => services.AddSingleton<TimeProvider>(clock) };
        var root = new ApiTests(isolated);
        var visitor = new ApiTests(isolated);
        using var admin = root.api;
        using var client = visitor.api;
        var credentials = new { account = isolated.SuperAccount, password = isolated.Password };
        await visitor.Call(TotpUrl, status: 401);
        foreach (var path in new[] { "/setup", "/enable", "/disable" })
            await visitor.Call(TotpUrl + path, new { currentPassword = "password", code = "123456" }, 401);
        await root.Login();
        async Task<bool> Enabled() => (await root.Call(TotpUrl))["enabled"]!.GetValue<bool>();
        Assert.False(await Enabled());
        var expired = await root.Call(TotpUrl + "/setup", new { });
        clock.Offset = TimeSpan.FromMinutes(6);
        var expiredAnswer = new Totp(Base32Encoding.ToBytes(expired["secret"]!.ToString())).ComputeTotp(clock.GetUtcNow().UtcDateTime);
        var invalid = await root.Call(TotpUrl + "/enable", new { currentPassword = isolated.Password, code = expiredAnswer }, 400);
        Assert.Equal("TOTP_SETUP_EXPIRED", invalid["details"]!["reason"]!.ToString());
        clock.Offset = TimeSpan.Zero;
        var setup = await root.Call(TotpUrl + "/setup", new { });
        var secret = setup["secret"]!.GetValue<string>();
        Assert.Equal(20, Base32Encoding.ToBytes(secret).Length);
        Assert.Equal(new OtpUri(OtpType.Totp, secret, setup["accountName"]!.ToString(), setup["issuer"]!.ToString()).ToString(),
            setup["otpauthUri"]!.ToString());
        var generator = new Totp(Base32Encoding.ToBytes(secret));
        string Code() => generator.ComputeTotp(clock.GetUtcNow().UtcDateTime);
        Assert.False(await Enabled());
        var badPassword = await root.Call(TotpUrl + "/enable", new { currentPassword = "invalid", code = Code() }, 400);
        Assert.Equal(ErrorCodes.CurrentPasswordInvalid, badPassword["code"]!.ToString());
        var valid = Code();
        var enable = await root.Call(TotpUrl + "/enable", new { currentPassword = isolated.Password, code = valid });
        Assert.True(enable["enabled"]!.GetValue<bool>());
        Assert.True(await Enabled());
        await root.Call(TotpUrl + "/setup", new { }, 409);
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessions>();
        var user = db.Main.Rows<User>().Single();
        Assert.True(user.TotpEnabled);
        var ciphertext = user.EncryptedTotpSecret;
        Assert.False(string.IsNullOrWhiteSpace(ciphertext));
        Assert.DoesNotContain(secret, ciphertext);
        Assert.DoesNotContain(ciphertext, System.Text.Json.JsonSerializer.Serialize(user));
        Assert.DoesNotContain(secret, (await root.Call("account/profile")).ToJsonString());
        async Task<string> Challenge()
        {
            var pending = await visitor.Call("auth/login", credentials);
            Assert.True(pending["requiresTwoFactor"]!.GetValue<bool>());
            Assert.False(pending["requiresTenantSelection"]!.GetValue<bool>());
            Assert.Null(pending["accessToken"]);
            Assert.Null(pending["refreshToken"]);
            Assert.Null(pending["user"]);
            Assert.DoesNotContain(secret, pending.ToJsonString());
            return pending["twoFactorToken"]!.GetValue<string>();
        }
        var twoFactorToken = await Challenge();
        Assert.Single(sessions.Online());
        var reused = await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = valid }, 400);
        Assert.Equal("TOTP_INVALID", reused["details"]!["reason"]!.ToString());
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = valid }, 401);
        twoFactorToken = await Challenge();
        clock.Offset = TimeSpan.FromSeconds(121);
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = Code() }, 401);
        twoFactorToken = await Challenge();
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = "12345x" }, 400);
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = Code() }, 401);
        Assert.Single(sessions.Online());
        var request = new { twoFactorToken = await Challenge(), code = Code() };
        var login = await visitor.Call(VerifyTotpUrl, request);
        Assert.False(login["requiresTwoFactor"]!.GetValue<bool>());
        Assert.True(login["user"]!["isSuperAdmin"]!.GetValue<bool>());
        await visitor.Call(VerifyTotpUrl, request, 401);
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken = await Challenge(), request.code }, 400);
        Assert.Equal(2, sessions.Online().Count());
        visitor.Token(login);
        var stale = await Challenge();
        clock.Offset += TimeSpan.FromSeconds(30);
        await visitor.Call(TotpUrl + "/disable", new { currentPassword = "invalid", code = Code() }, 400);
        await visitor.Call(TotpUrl + "/disable", new { currentPassword = isolated.Password, code = "00000" }, 400);
        Assert.True(await Enabled());
        var disable = await visitor.Call(TotpUrl + "/disable", new { currentPassword = isolated.Password, code = Code() });
        Assert.False(disable["enabled"]!.GetValue<bool>());
        Assert.False(await Enabled());
        var disabled = db.Main.Rows<User>().Single();
        Assert.False(disabled.TotpEnabled);
        Assert.Null(disabled.EncryptedTotpSecret);
        Assert.Null(disabled.TotpLastStep);
        await visitor.Call(VerifyTotpUrl, new { twoFactorToken = stale, code = Code() }, 401);
        Assert.NotNull((await visitor.Call("auth/login", credentials))["accessToken"]);
        var audit = System.Text.Json.JsonSerializer.Serialize(db.Main.Rows<AuditLog>().ToList());
        foreach (var sensitive in new[] { secret, ciphertext, request.twoFactorToken }) Assert.DoesNotContain(sensitive, audit);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SelectionForAnEnrolledTenantNeverIssuesASessionBeforeTotp(int kind)
    {
        var clock = new TestClock();
        using var isolated = new Host { TestServices = services => services.AddSingleton<TimeProvider>(clock) };
        var root = new ApiTests(isolated);
        var visitor = new ApiTests(isolated);
        using var admin = root.api;
        using var client = visitor.api;
        await root.Login();
        var tenant = await root.CreateTenant(kind, isolated.Password);
        var tenantId = Id(tenant);
        await root.Switch(tenantId);
        await root.Call(TotpUrl + "/setup", new { }, 403);
        var credentials = new { account = "owner", password = isolated.Password };
        visitor.Token(await visitor.Call("auth/login", credentials));
        var setup = await visitor.Call(TotpUrl + "/setup", new { });
        var generator = new Totp(Base32Encoding.ToBytes(setup["secret"]!.GetValue<string>()));
        string Code() => generator.ComputeTotp(clock.GetUtcNow().UtcDateTime);
        await visitor.Call(TotpUrl + "/enable", new { currentPassword = credentials.password, code = Code() });
        await visitor.Call("auth/logout", new { });
        client.DefaultRequestHeaders.Authorization = null;
        await root.Switch("0");
        await root.CreateTenant(3 - kind, isolated.Password);
        var choices = await visitor.Call("auth/login", credentials);
        Assert.True(choices["requiresTenantSelection"]!.GetValue<bool>());
        var selectionToken = choices["selectionToken"]!.ToString();
        var pending = await visitor.Call("auth/login/select-tenant", new { selectionToken, tenantId });
        Assert.True(pending["requiresTwoFactor"]!.GetValue<bool>());
        Assert.Null(pending["accessToken"]);
        Assert.Null(pending["user"]);
        var twoFactorToken = pending["twoFactorToken"]!.ToString();
        await visitor.Call("auth/login/select-tenant", new { selectionToken, tenantId }, 401);
        await visitor.Call("auth/login/select-tenant", new { selectionToken = twoFactorToken, tenantId }, 401);
        clock.Offset = TimeSpan.FromSeconds(30);
        var result = await visitor.Call(VerifyTotpUrl, new { twoFactorToken, code = Code() });
        Assert.Equal(tenantId, result["user"]!["tenantId"]!.ToString());
        visitor.Token(result);
        Assert.True((await visitor.Call(TotpUrl))["enabled"]!.GetValue<bool>());
        using var scope = isolated.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<Database>().For(long.Parse(tenantId));
        Assert.Equal(2, store.Rows<AuditLog>().Where(a => a.Action == "LOGIN" && a.StatusCode == 200).Count());
    }
}
