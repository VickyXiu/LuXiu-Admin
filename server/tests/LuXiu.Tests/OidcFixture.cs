using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Tokens;
using Xunit;

// 内存中的测试颁发者，密钥不出进程。所有请求由此处理器响应，不建立网络连接。
internal sealed class OidcFixture(string subject) : HttpMessageHandler
{
    internal const string Issuer = "https://id.example.org";
    private readonly RSA signing = RSA.Create(2048);
    private readonly RSA unrelated = RSA.Create(2048);
    internal string Nonce { get; set; } = "";
    internal string ExpectedChallenge { get; set; } = "";
    internal string Scenario { get; set; } = "";
    internal int DiscoveryRequests { get; private set; }
    internal int PublicKeyRequests { get; private set; }
    internal int TokenRequests { get; private set; }
    internal int UserInfoRequests { get; private set; }

    internal object PublicKeys()
    {
        var rotated = Scenario == "rotation";
        var key = (rotated ? unrelated : signing).ExportParameters(false);
        return new { keys = new[] { new { kty = "RSA", kid = rotated ? "two" : "one", use = "sig", alg = "RS256",
            n = Base64UrlEncoder.Encode(key.Modulus!), e = Base64UrlEncoder.Encode(key.Exponent!) } } };
    }

    private string IdToken()
    {
        var key = new RsaSecurityKey(Scenario is "wrong-key" or "rotation" ? unrelated : signing)
        {
            KeyId = Scenario == "rotation" ? "two" : "one"
        };
        var start = DateTime.UtcNow.AddMinutes(Scenario == "expired" ? -30 : -1);
        var claims = new List<Claim> { new("preferred_username", "meilin") };
        if (Scenario != "missing-subject") claims.Add(new("sub", subject));
        if (Scenario != "missing-nonce") claims.Add(new("nonce", Scenario == "wrong-nonce" ? "mismatch" : Nonce));
        if (Scenario != "missing-iat") claims.Add(new("iat", new DateTimeOffset(start).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64));
        if (Scenario == "wrong-party") claims.Add(new("azp", "other"));
        var token = new JwtSecurityToken(Scenario == "issuer" ? Issuer + "/other" : Issuer,
            Scenario == "audience" ? "other" : "example", claims, start, start.AddMinutes(10),
            Scenario == "unsigned" ? null : new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Assert.Equal("id.example.org", request.RequestUri!.Host);
        object body;
        switch (request.RequestUri.AbsolutePath)
        {
            case "/.well-known/openid-configuration":
            case "/custom/discovery":
                DiscoveryRequests++;
                body = new
                {
                    issuer = Scenario == "metadata-issuer" ? Issuer + "/other" : Issuer,
                    authorization_endpoint = Issuer + "/login",
                    token_endpoint = Scenario == "untrusted-token" ? "https://wrong.example.org/token" : Issuer + "/token",
                    userinfo_endpoint = Issuer + "/user",
                    jwks_uri = Scenario == "untrusted-keys" ? "https://wrong.example.org/jwks" : Issuer + "/jwks",
                    id_token_signing_alg_values_supported = new[] { "RS256" },
                    token_endpoint_auth_methods_supported = new[] { "client_secret_basic" }
                };
                break;
            case "/jwks":
                PublicKeyRequests++;
                body = PublicKeys();
                break;
            case "/token":
                TokenRequests++;
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
                var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal("authorization_code", form["grant_type"].ToString());
                Assert.Equal(ExpectedChallenge, WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))));
                body = Scenario == "missing-token" ? new { access_token = "access" } : (object)new { access_token = "access", id_token = IdToken() };
                break;
            case "/user":
                UserInfoRequests++;
                Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
                body = new { sub = Scenario == "userinfo-subject" ? "other" : subject, preferred_username = "" };
                break;
            default: throw new InvalidOperationException();
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { signing.Dispose(); unrelated.Dispose(); }
        base.Dispose(disposing);
    }
}
