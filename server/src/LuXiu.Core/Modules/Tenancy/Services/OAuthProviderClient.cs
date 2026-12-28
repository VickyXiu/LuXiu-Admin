using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace LuXiu.Core;

/// <summary>外部授权码登录适配器。</summary>
public interface IOAuthProviderClient
{
    /// <summary>构造公开授权地址。</summary>
    string Authorize(string type, ProviderConfig config, string state, string verifier);
    /// <summary>通过服务端令牌端点及用户信息端点验证身份。</summary>
    Task<ExternalProfile> ExchangeAsync(string type, ProviderConfig config, string secret, string code, string verifier, CancellationToken ct);
}

/// <summary>企业微信、钉钉、飞书与标准授权码及 UserInfo 端点。</summary>
public sealed class OAuthProviderClient : IOAuthProviderClient
{
    private static readonly HttpClient Http = new(PublicHttp.Handler()) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 };

    /// <inheritdoc/>
    public string Authorize(string type, ProviderConfig c, string state, string verifier)
    {
        Dictionary<string, string?> args = new() { ["state"] = state, ["redirect_uri"] = c.RedirectUri };
        if (type == "WECOM")
        {
            args["appid"] = c.CorpId;
            args["agentid"] = c.AgentId;
            if (new Uri(c.AuthorizeUrl).AbsolutePath.EndsWith("/sso/login", StringComparison.OrdinalIgnoreCase))
                args["login_type"] = "CorpApp";
        }
        else
        {
            args["client_id"] = c.ClientId;
            args["response_type"] = "code";
            if (c.Scope.Length > 0) args["scope"] = c.Scope;
            if (type == "DINGTALK") args["prompt"] = "consent";
            if (type == "OIDC")
            {
                args["code_challenge_method"] = "S256";
                args["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            }
        }
        return QueryHelpers.AddQueryString(c.AuthorizeUrl, args);
    }

    private static async Task<JsonElement> Read(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await Http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (json.TryGetProperty("errcode", out var error) && error.GetInt32() != 0) throw new Fault(ErrorCodes.ExternalAuthFailed);
        return json.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object ? data : json;
    }

    /// <inheritdoc/>
    public async Task<ExternalProfile> ExchangeAsync(string type, ProviderConfig c, string secret, string code,
        string verifier, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, c.TokenUrl);
        if (type == "WECOM")
        {
            request.Method = HttpMethod.Get;
            request.RequestUri = new Uri(QueryHelpers.AddQueryString(c.TokenUrl,
                new Dictionary<string, string?> { ["corpid"] = c.CorpId, ["corpsecret"] = secret }));
        }
        else if (type == "DINGTALK")
            request.Content = JsonContent.Create(new { clientId = c.ClientId, clientSecret = secret, code, grantType = "authorization_code" });
        else
        {
            Dictionary<string, string> args = new() { ["client_id"] = c.ClientId, ["client_secret"] = secret,
                ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = c.RedirectUri };
            if (type == "OIDC") args["code_verifier"] = verifier;
            request.Content = type == "FEISHU" ? JsonContent.Create(args) : new FormUrlEncodedContent(args);
        }
        var token = (await Read(request, ct)).GetProperty(type == "DINGTALK" ? "accessToken" : "access_token").GetString();
        if (string.IsNullOrWhiteSpace(token)) throw new Fault(ErrorCodes.ExternalAuthFailed);
        using var info = new HttpRequestMessage(HttpMethod.Get, c.UserInfoUrl);
        if (type == "WECOM")
            info.RequestUri = new Uri(QueryHelpers.AddQueryString(c.UserInfoUrl,
                new Dictionary<string, string?> { ["access_token"] = token, ["code"] = code }));
        else if (type == "DINGTALK") info.Headers.Add("x-acs-dingtalk-access-token", token);
        else info.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var profile = await Read(info, ct);
        string? Field(string key) => profile.TryGetProperty(key, out var value) ? value.GetString() : null;
        var id = type switch
        {
            "WECOM" => Field("userid") ?? Field("UserId"),
            "FEISHU" => Field("open_id"),
            "DINGTALK" => Field("openId") ?? Field("unionId"),
            _ => Field("sub") ?? Field("id")
        };
        if (string.IsNullOrWhiteSpace(id)) throw new Fault(ErrorCodes.ExternalAuthFailed);
        return new(id, Field("preferred_username") ?? id, Field("name") ?? Field("nick") ?? id, Field("email"));
    }
}
