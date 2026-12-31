using System.Net;
using System.Text.Json;
using LuXiu.Core;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class OidcTests
{
    private static ServiceProvider Services(OidcFixture authority)
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddHttpClient<OidcService>().ConfigurePrimaryHttpMessageHandler(() => authority);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task OfflinePublicKeysValidateSignedIdentityWithoutDiscoveryOrUserInfo()
    {
        using var authority = new OidcFixture("account-23");
        using var services = Services(authority);
        var oidc = services.GetRequiredService<OidcService>();
        var settings = new
        {
            issuer = OidcFixture.Issuer, clientId = "example", scope = "openid profile",
            authorizeUrl = OidcFixture.Issuer + "/login", tokenUrl = OidcFixture.Issuer + "/token",
            redirectUri = "https://client.example.org/auth", jwks = authority.PublicKeys()
        };
        var config = ProviderConfig.Parse("OIDC", JsonSerializer.Serialize(settings));
        var formatted = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        Assert.True(config.SamePublicKeys(ProviderConfig.Parse("OIDC", formatted)));
        authority.Nonce = OidcService.Nonce();
        var link = await oidc.Authorize(config, "state", "verifier", authority.Nonce, default);
        authority.ExpectedChallenge = QueryHelpers.ParseQuery(new Uri(link).Query)["code_challenge"].ToString();
        var profile = await oidc.Exchange(config, "local", "code", "verifier", authority.Nonce, default);
        Assert.Equal("account-23", profile.ExternalId);
        Assert.Equal("meilin", profile.Account);
        Assert.Empty(profile.Name);
        Assert.Equal(1, authority.TokenRequests);
        Assert.Equal(0, authority.DiscoveryRequests + authority.PublicKeyRequests + authority.UserInfoRequests);
    }

    [Fact]
    public async Task DiscoveryRefreshesRotatedKeysWithoutRedeemingTheCodeTwice()
    {
        using var authority = new OidcFixture("profile-82");
        using var services = Services(authority);
        var oidc = services.GetRequiredService<OidcService>();
        var config = ProviderConfig.Parse("OIDC", JsonSerializer.Serialize(new
        {
            issuer = OidcFixture.Issuer, clientId = "example", scope = "openid",
            redirectUri = "https://client.example.org/auth"
        }));
        authority.Nonce = OidcService.Nonce();
        var link = await oidc.Authorize(config, "state", "verifier", authority.Nonce, default);
        authority.ExpectedChallenge = QueryHelpers.ParseQuery(new Uri(link).Query)["code_challenge"].ToString();
        Assert.Equal(1, authority.PublicKeyRequests);
        authority.Scenario = "rotation";
        var profile = await oidc.Exchange(config, "secret", "code", "verifier", authority.Nonce, default);
        Assert.Equal("profile-82", profile.ExternalId);
        Assert.Equal(1, authority.TokenRequests);
        Assert.Equal(1, authority.UserInfoRequests);
        Assert.Equal(2, authority.PublicKeyRequests);
        Assert.Equal(2, authority.DiscoveryRequests);
    }

    [Theory]
    [InlineData("metadata-issuer")]
    [InlineData("untrusted-token")]
    [InlineData("untrusted-keys")]
    public async Task MismatchedDiscoveryCannotRedirectCredentials(string scenario)
    {
        using var authority = new OidcFixture("account") { Scenario = scenario };
        using var services = Services(authority);
        var oidc = services.GetRequiredService<OidcService>();
        var config = ProviderConfig.Parse("OIDC", JsonSerializer.Serialize(new
        {
            issuer = OidcFixture.Issuer, clientId = "example", scope = "openid", metadataAddress = OidcFixture.Issuer + "/custom/discovery",
            redirectUri = "https://client.example.org/auth"
        }));
        var error = await Assert.ThrowsAsync<Fault>(() => oidc.Authorize(config, "state", "verifier", OidcService.Nonce(), default));
        Assert.Equal(ErrorCodes.ExternalAuthFailed, error.Code);
        Assert.Equal(1, authority.DiscoveryRequests);
        Assert.Equal(0, authority.TokenRequests + authority.UserInfoRequests);
    }

    [Fact]
    public void OnlyPublicKeysAndExplicitPrivateNetworkOriginsAreAllowed()
    {
        var json = JsonSerializer.Serialize(new
        {
            issuer = OidcFixture.Issuer, clientId = "example", scope = "openid",
            authorizeUrl = OidcFixture.Issuer + "/login", tokenUrl = OidcFixture.Issuer + "/token",
            redirectUri = "https://client.example.org/auth", jwks = new { keys = new[] { new { kty = "RSA", d = "forbidden" } } }
        });
        Assert.Throws<Fault>(() => ProviderConfig.Parse("OIDC", json));
        var cfg = new ConfigurationBuilder().AddInMemoryCollection().Build();
        cfg["Oidc:TrustedOrigins:0"] = "http://login.corp.internal";
        Assert.Throws<InvalidOperationException>(() => PublicHttp.OidcHandler(cfg));
        cfg["Oidc:TrustedOrigins:0"] = "https://login.corp.internal:8443";
        using var handler = PublicHttp.OidcHandler(cfg);
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.False(handler.UseProxy);
        Assert.Null(handler.SslOptions.RemoteCertificateValidationCallback);
        Assert.True(PublicHttp.PrivateNetwork(IPAddress.Parse("10.3.4.5")));
        Assert.True(PublicHttp.PrivateNetwork(IPAddress.Parse("fd00::100")));
        Assert.False(PublicHttp.PrivateNetwork(IPAddress.Loopback));
        Assert.False(PublicHttp.PrivateNetwork(IPAddress.IPv6Loopback));
    }
}
