using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LuXiu.Core;

/// <summary>OIDC 授权码模式。仅缓存公开发现文档，不缓存令牌、验证码或用户信息。</summary>
public sealed class OidcService(HttpClient http, HybridCache cache)
{
    private static readonly string[] Algorithms =
    [
        SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSha384, SecurityAlgorithms.RsaSha512,
        SecurityAlgorithms.RsaSsaPssSha256, SecurityAlgorithms.RsaSsaPssSha384, SecurityAlgorithms.RsaSsaPssSha512,
        SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.EcdsaSha384, SecurityAlgorithms.EcdsaSha512
    ];

    private static OpenIdConnectProtocolValidator Validator() => new()
    {
        RequireNonce = true, RequireSub = true, RequireTimeStampInNonce = true, NonceLifetime = TimeSpan.FromMinutes(5)
    };

    internal static string Nonce() => Validator().GenerateNonce();

    private static Fault Invalid() => new(ErrorCodes.ExternalAuthFailed);

    private sealed class Documents(ProviderConfig config, HttpClient http, HybridCache cache, bool refresh) : IDocumentRetriever
    {
        public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            if (address != config.Discovery && !config.Matches(address, config.JwksUri)) throw Invalid();
            var key = "oidc:document:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address)));
            var options = new HybridCacheEntryOptions
            {
                Flags = HybridCacheEntryFlags.DisableDistributedCache |
                    (refresh ? HybridCacheEntryFlags.DisableLocalCacheRead : HybridCacheEntryFlags.None),
                Expiration = TimeSpan.FromMinutes(10),
                LocalCacheExpiration = TimeSpan.FromMinutes(10)
            };
            return await cache.GetOrCreateAsync<string>(key, async ct =>
                await new HttpDocumentRetriever(http) { RequireHttps = true }.GetDocumentAsync(address, ct),
                options, cancellationToken: cancel);
        }
    }

    internal async Task<OpenIdConnectConfiguration> Metadata(ProviderConfig config, CancellationToken ct, bool refresh = false)
    {
        OpenIdConnectConfiguration metadata;
        if (config.Jwks is { } keys)
        {
            metadata = new OpenIdConnectConfiguration
            {
                Issuer = config.Issuer, AuthorizationEndpoint = config.AuthorizeUrl, TokenEndpoint = config.TokenUrl,
                UserInfoEndpoint = config.UserInfoUrl, JsonWebKeySet = new JsonWebKeySet(keys.GetRawText())
            };
            foreach (var key in metadata.JsonWebKeySet.GetSigningKeys()) metadata.SigningKeys.Add(key);
        }
        else
        {
            metadata = await OpenIdConnectConfigurationRetriever.GetAsync(config.Discovery,
                new Documents(config, http, cache, refresh), ct);
            if (!config.Matches(metadata.JwksUri, config.JwksUri)) throw Invalid();
        }
        if (metadata.Issuer != config.Issuer || metadata.SigningKeys.Count == 0 ||
            !config.Matches(metadata.AuthorizationEndpoint, config.AuthorizeUrl) ||
            !config.Matches(metadata.TokenEndpoint, config.TokenUrl) ||
            (!string.IsNullOrEmpty(metadata.UserInfoEndpoint) || config.UserInfoUrl.Length != 0) &&
                !config.Matches(metadata.UserInfoEndpoint, config.UserInfoUrl) ||
            metadata.IdTokenSigningAlgValuesSupported.Count > 0 && !metadata.IdTokenSigningAlgValuesSupported.Intersect(Algorithms).Any())
            throw Invalid();
        return metadata;
    }

    internal async Task<string> Authorize(ProviderConfig config, string state, string verifier, string nonce, CancellationToken ct)
    {
        try
        {
            var metadata = await Metadata(config, ct);
            return QueryHelpers.AddQueryString(metadata.AuthorizationEndpoint, new Dictionary<string, string?>
            {
                ["client_id"] = config.ClientId, ["response_type"] = "code", ["redirect_uri"] = config.RedirectUri,
                ["scope"] = config.Scope, ["state"] = state, ["nonce"] = nonce, ["code_challenge_method"] = "S256",
                ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            });
        }
        catch (Exception) when (!ct.IsCancellationRequested) { throw Invalid(); }
    }

    private static async Task<JwtSecurityToken> Validate(OpenIdConnectConfiguration metadata, ProviderConfig config,
        string token, string accessToken, string nonce)
    {
        var parameters = new TokenValidationParameters
        {
            RequireSignedTokens = true, ValidateIssuerSigningKey = true, IssuerSigningKeys = metadata.SigningKeys,
            ValidAlgorithms = metadata.IdTokenSigningAlgValuesSupported.Count == 0
                ? Algorithms : metadata.IdTokenSigningAlgValuesSupported.Intersect(Algorithms),
            ValidateIssuer = true, ValidIssuer = config.Issuer,
            RequireAudience = true, ValidateAudience = true, ValidAudience = config.ClientId,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            RequireExpirationTime = true, ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1)
        };
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var result = await handler.ValidateTokenAsync(token, parameters);
        if (result.Exception is SecurityTokenSignatureKeyNotFoundException missing) throw missing;
        if (!result.IsValid || result.SecurityToken is not JwtSecurityToken jwt || string.IsNullOrWhiteSpace(jwt.Subject)
            || jwt.IssuedAt == DateTime.MinValue || jwt.IssuedAt > DateTime.UtcNow + parameters.ClockSkew ||
            jwt.IssuedAt >= jwt.ValidTo || (jwt.Audiences.Skip(1).Any() || jwt.Payload.Azp != null) && jwt.Payload.Azp != config.ClientId)
            throw Invalid();
        Validator().ValidateTokenResponse(new OpenIdConnectProtocolValidationContext
        {
            ClientId = config.ClientId, Nonce = nonce, ValidatedIdToken = jwt,
            ProtocolMessage = new OpenIdConnectMessage { IdToken = token, AccessToken = accessToken }
        });
        return jwt;
    }

    internal async Task<ExternalProfile> Exchange(ProviderConfig config, string secret, string code,
        string verifier, string nonce, CancellationToken ct)
    {
        var metadata = await Metadata(config, ct);
        using var request = new HttpRequestMessage(HttpMethod.Post, metadata.TokenEndpoint);
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = config.RedirectUri,
            ["code_verifier"] = verifier, ["client_id"] = config.ClientId
        };
        var methods = metadata.TokenEndpointAuthMethodsSupported;
        if (methods.Count == 0 || methods.Contains("client_secret_basic"))
        {
            var credentials = WebUtility.UrlEncode(config.ClientId) + ":" + WebUtility.UrlEncode(secret);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes(credentials)));
        }
        else if (methods.Contains("client_secret_post")) form["client_secret"] = secret;
        else throw Invalid();

        request.Content = new FormUrlEncodedContent(form);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var token = tokens.GetProperty("id_token").GetString();
        var access = tokens.GetProperty("access_token").GetString();
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(token)) throw Invalid();

        JwtSecurityToken jwt;
        try { jwt = await Validate(metadata, config, token, access, nonce); }
        catch (SecurityTokenSignatureKeyNotFoundException) when (config.Jwks == null)
        {
            // 颁发者轮换公钥时仅重新获取一次公开元数据，授权码只能兑换一次。
            metadata = await Metadata(config, ct, refresh: true);
            jwt = await Validate(metadata, config, token, access, nonce);
        }

        JsonElement info = default;
        if (!string.IsNullOrEmpty(metadata.UserInfoEndpoint))
        {
            using var query = new HttpRequestMessage(HttpMethod.Get, metadata.UserInfoEndpoint);
            query.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            using var reply = await http.SendAsync(query, ct);
            reply.EnsureSuccessStatusCode();
            info = await reply.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (info.GetProperty("sub").GetString() != jwt.Subject) throw Invalid();
        }
        string? Field(string name) => info.ValueKind == JsonValueKind.Object && info.TryGetProperty(name, out var value)
            ? value.GetString() : jwt.Claims.FirstOrDefault(c => c.Type == name)?.Value;
        var display = UserIdentity.NameForDisplay(jwt.Subject, Field("name")) ?? UserIdentity.NameForDisplay(jwt.Subject, Field("nickname"));
        return new(jwt.Subject, Field("preferred_username") ?? "", display ?? "", Field("email"));
    }
}
