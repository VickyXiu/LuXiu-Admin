using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private sealed class StubDirectory(string key) : ILdapAuthenticator
    {
        public Task<bool> TestAsync(ProviderConfig config, string secret, CancellationToken ct) => Task.FromResult(secret == key);
        public Task<ExternalProfile?> AuthenticateAsync(ProviderConfig config, string secret, string account, string password, CancellationToken ct)
            => Task.FromResult<ExternalProfile?>(secret == key && password == key ? new("guid-" + account, account, "guid-" + account) : null);
    }

    private const string ExternalSubject = "8172394506135294042";

    private sealed class OAuthEndpoints(object profile) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = request.RequestUri!.AbsolutePath switch
                {
                    "/token" => JsonContent.Create(new { access_token = "test" }),
                    "/user" => JsonContent.Create(profile),
                    _ => throw new InvalidOperationException()
                }
            });
    }

    [Theory]
    [InlineData(null, null, "")]
    [InlineData("", "  ", "")]
    [InlineData(ExternalSubject, null, "")]
    [InlineData(null, ExternalSubject, "")]
    [InlineData("  ", "小林", "小林")]
    [InlineData(ExternalSubject, "小林", "小林")]
    [InlineData(" 林青 ", "小林", "林青")]
    public async Task OAuthNamesOnlyUseNonEmptyNameOrNickname(string? name, string? nick, string expected)
    {
        using var http = new HttpClient(new OAuthEndpoints(new { open_id = ExternalSubject, name, nick }));
        var config = new ProviderConfig { TokenUrl = "https://id.example.org/token", UserInfoUrl = "https://id.example.org/user" };
        var profile = await new OAuthProviderService(http).ExchangeAsync("FEISHU", config, "test", "code", default);
        Assert.Equal(ExternalSubject, profile.ExternalId);
        Assert.Empty(profile.Account);
        Assert.Equal(expected, profile.Name);
    }

    [Fact]
    public async Task ExternalAuthDirectorySecretsAndExplicitBinding()
    {
        var key = Guid.NewGuid().ToString("N");
        var clock = new TestClock();
        using var isolated = new Host { TestServices = s => s.AddSingleton<TimeProvider>(clock)
            .AddSingleton<ILdapAuthenticator>(new StubDirectory(key)) };
        var p = new ApiTests(isolated);
        var tenant = await p.NewOwner(2);
        var tenantCode = tenant["code"]!.ToString();
        var config = JsonSerializer.Serialize(new { host = "directory.example.org", baseDn = "dc=example", bindDn = "cn=reader", userFilter = "(uid={account})" });
        var input = new ProviderInput("LDAP", "directory", "Directory", config, key, Enabled: true, SortNo: 0);
        var row = await p.Call("auth-providers", input, 201);
        var id = long.Parse(Id(row));
        var path = "auth-providers/" + id;
        Assert.Equal("******", row["secret"]!.ToString());
        Assert.True(row["hasSecret"]!.GetValue<bool>());
        var listed = (await p.Call("auth-providers")).ToString();
        Assert.False(listed.Contains(key, StringComparison.Ordinal) || listed.Contains("secretCipher", StringComparison.Ordinal));
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(Id(tenant))));
        var cipher = store.Get<AuthProvider>(id).SecretCipher;
        Assert.True(cipher.Length > key.Length && cipher != key);
        var options = await p.Call("auth/providers?tenantCode=" + tenantCode);
        Assert.Equal(5, options["providers"]![0]!.AsObject().Count);
        Assert.Null(options["providers"]![0]!["configJson"]);
        var login = new LdapLoginInput(id, "directoryuser", key, tenantCode);
        await p.Call("auth/ldap", login with { Password = "invalid" }, 401);
        int before = store.Rows<User>().Count();
        Assert.Equal(ErrorCodes.ExternalUnbound, (await p.Call("auth/ldap", login, 403))["code"]!.ToString());
        Assert.Equal(before, store.Rows<User>().Count());
        Assert.Empty(store.Rows<UserIdentity>().ToList());
        var update = input with { Secret = "******", Version = Number(row, "version") };
        var updated = await p.Call(path, update, method: "PUT");
        await p.Call(path, update, 409, "PUT");
        Assert.True(store.Get<AuthProvider>(id).SecretCipher == cipher);
        Assert.True((await p.Call(path + "/test", new { }))["ok"]!.GetValue<bool>());
        await p.Call("users", new { account = "bound", realName = "Bound", status = 1,
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await p.CreatePosition(), initialPassword = isolated.Password }, 201);
        var member = new ApiTests(isolated);
        member.Token(await member.Call("auth/login", new { account = "bound", password = isolated.Password, tenantId = Id(tenant) }));
        await member.Call("auth-providers", status: 403);
        var directoryBinding = await member.Call("account/bindings/ldap", login, 201);
        Assert.Equal("", directoryBinding["externalName"]!.ToString());
        Assert.Equal(login.Account, directoryBinding["externalAccount"]!.ToString());
        Assert.Equal("", store.Get<UserIdentity>(long.Parse(Id(directoryBinding))).ExternalName);
        var signed = await p.Call("auth/ldap", login);
        Assert.Equal("bound", signed["user"]!["account"]!.ToString());
        Assert.NotNull(signed["refreshToken"]);
        await p.Call("auth/ldap", login);
        var generator = await member.EnrollForExternalSignIn(clock);
        var uid = long.Parse(signed["user"]!["userId"]!.ToString());
        var user = store.Get<User>(uid);
        user.PasswordHash = "";
        store.Save(user, user.Version);
        await member.CompleteExternalTotp(await member.Call("auth/ldap", login), generator, clock);
        var unavailable = await member.Call("account/verify-password", new { password = isolated.Password }, 400);
        Assert.Equal(ErrorCodes.LocalPasswordUnavailable, unavailable["code"]!.ToString());
        // 锁定列禁止常规资料更新，与 AccountLocks 使用相同的定向写入方式。
        Assert.Equal(1, store.Db.Ado.ExecuteCommand(
            "UPDATE sys_user SET locked_until=@until WHERE tenant_id=@tenant AND id=@uid",
            new { until = DateTime.UtcNow.AddMinutes(3), tenant = store.TenantId, uid }));
        await p.Call("auth/ldap", login, 423);
        user.Status = 2;
        store.Save(user, user.Version);
        await p.Call("auth/ldap", login, 401);
        await p.Call(path, update with { Enabled = false, Version = Number(updated, "version"), Secret = "" }, method: "PUT");
        await p.Call("auth/ldap", login, 403);
        await p.NewOwner();
        Assert.Empty((await p.Call("auth-providers")).AsArray());
        await p.Call(path + "/test", new { }, 404);
    }

    [Fact]
    public async Task ExternalAuthOAuthReplayAndBinding()
    {
        using var authority = new OidcFixture(ExternalSubject);
        var clock = new TestClock();
        using var isolated = new Host { TestServices = s => s.AddSingleton<TimeProvider>(clock).AddHttpClient<OidcService>()
            .ConfigurePrimaryHttpMessageHandler(() => authority) };
        var p = new ApiTests(isolated);
        var tenant = await p.NewOwner();
        var tenantCode = tenant["code"]!.ToString();
        var config = JsonSerializer.Serialize(new { issuer = OidcFixture.Issuer, clientId = "example", scope = "openid", authorizeUrl = "https://id.example.org/login",
            tokenUrl = "https://id.example.org/token", userInfoUrl = "https://id.example.org/user", redirectUri = "https://client.example.org/auth" });
        var input = new ProviderInput("OIDC", "oidc", "Identity", config, isolated.Password, Enabled: true, SortNo: 0);
        await p.Call("auth-providers", input with { ConfigJson = config.Replace("id.example.org", "127.0.0.1") }, 400);
        var row = await p.Call("auth-providers", input, 201);
        var path = "auth/oauth/" + Id(row);
        async Task<object> Callback(string code, bool bind = false)
        {
            var link = await p.Call(path + "/authorize", new { tenantCode, bind });
            var state = link["state"]!.ToString();
            var url = new Uri(link["authorizeUrl"]!.ToString());
            Assert.Equal("/login", url.AbsolutePath);
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query);
            Assert.Equal(state, query["state"].ToString());
            Assert.Equal("S256", query["code_challenge_method"].ToString());
            authority.ExpectedChallenge = query["code_challenge"].ToString();
            authority.Nonce = query["nonce"].ToString();
            Assert.False(string.IsNullOrEmpty(authority.Nonce));
            Assert.NotEqual(state, authority.Nonce);
            return new { code, state };
        }
        var action = path + "/callback";
        Assert.True((await p.Call("auth-providers/" + Id(row) + "/test", new { }))["ok"]!.GetValue<bool>());
        foreach (var invalid in new[] { "missing-token", "unsigned", "wrong-key", "issuer", "audience", "expired",
            "missing-iat", "missing-subject", "missing-nonce", "wrong-nonce", "wrong-party", "userinfo-subject" })
        {
            authority.Scenario = invalid;
            var before = authority.UserInfoRequests;
            var bad = await Callback("invalid");
            Assert.Equal(ErrorCodes.ExternalAuthFailed, (await p.Call(action, bad, 401))["code"]!.ToString());
            Assert.Equal(before + (invalid == "userinfo-subject" ? 1 : 0), authority.UserInfoRequests);
            Assert.Equal(ErrorCodes.OAuthStateInvalid, (await p.Call(action, bad, 400))["code"]!.ToString());
        }
        authority.Scenario = "";
        var first = await Callback("unlinked");
        await p.Call(action, first, 403);
        await p.Call(action, first, 400);
        var stolen = await Callback("ownerlink", true);
        var original = p.api.DefaultRequestHeaders.Authorization;
        p.api.DefaultRequestHeaders.Authorization = null;
        await p.Call(action, stolen, 401);
        p.api.DefaultRequestHeaders.Authorization = original;
        await p.Call(action, stolen, 400);
        var linked = await p.Call(action, await Callback("ownerlink", true));
        Assert.True(linked["bound"]!.GetValue<bool>());
        Assert.Equal("", linked["binding"]!["externalName"]!.ToString());
        Assert.Equal("", linked["binding"]!["externalAccount"]!.ToString());
        var item = Assert.Single((await p.Call("account/bindings")).AsArray())!;
        Assert.Equal("", item["externalName"]!.ToString());
        Assert.Equal(ExternalSubject, item["externalId"]!.ToString());
        var binding = Id(item);
        var changedIssuer = input with { ConfigJson = config.Replace("id.example.org", "login.example.org"),
            Version = Number(row, "version"), Secret = "" };
        Assert.Equal(ErrorCodes.ProviderInUse,
            (await p.Call("auth-providers/" + Id(row), changedIssuer, 409, "PUT"))["code"]!.ToString());
        using (var scope = isolated.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            var store = db.For(db.Main.Get<Tenant>(long.Parse(Id(tenant))));
            var bindingId = long.Parse(binding);
            Assert.Equal("", store.Get<UserIdentity>(bindingId).ExternalName);
            Assert.Equal(1, store.Db.Updateable<UserIdentity>().SetColumns(x => x.ExternalName == ExternalSubject)
                .Where(x => x.Id == bindingId && x.TenantId == store.Owner).ExecuteCommand());
            var existing = Assert.Single((await p.Call("account/bindings")).AsArray())!;
            Assert.Equal("", existing["externalName"]!.ToString());
            Assert.Equal(ExternalSubject, existing["externalId"]!.ToString());
            Assert.Equal(1, store.Db.Updateable<UserIdentity>().SetColumns(x => x.ExternalName == "林青")
                .Where(x => x.Id == bindingId && x.TenantId == store.Owner).ExecuteCommand());
            Assert.Equal("林青", Assert.Single((await p.Call("account/bindings")).AsArray())!["externalName"]!.ToString());
        }
        var ownerLogin = await p.Call(action, await Callback("ownerlink"));
        Assert.Equal("owner", ownerLogin["user"]!["account"]!.ToString());
        p.Token(ownerLogin);
        var generator = await p.EnrollForExternalSignIn(clock);
        await p.CompleteExternalTotp(await p.Call(action, await Callback("ownerlink")), generator, clock);
        await p.Call("account/bindings/" + binding, method: "DELETE");
        Assert.Empty((await p.Call("account/bindings")).AsArray());
        var edit = "auth-providers/" + Id(row);
        var updated = await p.Call(edit, input with { Secret = "", Version = Number(row, "version") }, method: "PUT");
        var request = await Callback("external");
        Assert.Equal(ErrorCodes.ExternalUnbound, (await p.Call(action, request, 403))["code"]!.ToString());
        await p.Call(action, request, 400);
        Assert.Empty((await p.Call("account/bindings")).AsArray());
        await p.Call(edit + "?version=" + Number(updated, "version"), method: "DELETE");
        Assert.Empty((await p.Call("auth-providers")).AsArray());
    }
}
