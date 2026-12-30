using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace LuXiu.Core;

/// <summary>外部授权码登录适配器。</summary>
public interface IOAuthProviderClient
{
    /// <summary>构造公开授权地址。</summary>
    string Authorize(string type, ProviderConfig config, string state);
    /// <summary>通过服务端令牌端点及用户信息端点验证身份。</summary>
    Task<ExternalProfile> ExchangeAsync(string type, ProviderConfig config, string secret, string code, CancellationToken ct);
}

/// <summary>企业微信、钉钉与飞书授权码端点。OIDC 独立执行元数据和签名校验。</summary>
public sealed class OAuthProviderClient(HttpClient http) : IOAuthProviderClient
{
    /// <inheritdoc/>
    public string Authorize(string type, ProviderConfig c, string state)
    {
        if (type is not ("WECOM" or "DINGTALK" or "FEISHU")) throw ProviderConfig.Invalid();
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
        }
        return QueryHelpers.AddQueryString(c.AuthorizeUrl, args);
    }

    private async Task<JsonElement> Read(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (json.TryGetProperty("errcode", out var error) && error.GetInt32() != 0) throw new Fault(ErrorCodes.ExternalAuthFailed);
        return json.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object ? data : json;
    }

    /// <inheritdoc/>
    public async Task<ExternalProfile> ExchangeAsync(string type, ProviderConfig c, string secret, string code,
        CancellationToken ct)
    {
        if (type is not ("WECOM" or "DINGTALK" or "FEISHU")) throw ProviderConfig.Invalid();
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
            request.Content = JsonContent.Create(args);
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
            _ => throw ProviderConfig.Invalid()
        };
        if (string.IsNullOrWhiteSpace(id)) throw new Fault(ErrorCodes.ExternalAuthFailed);
        var name = UserIdentity.NameForDisplay(id, Field("name")) ?? UserIdentity.NameForDisplay(id, Field("nick"));
        return new(id, Field("preferred_username") ?? "", name ?? "", Field("email"));
    }
}
