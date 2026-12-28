using System.Net;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>非敏感的认证源连接参数。未知字段一律拒绝，避免密钥混入公开配置。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ProviderConfig
{
    /// <summary>目录主机。</summary>
    public string Host { get; init; } = "";
    /// <summary>目录端口。</summary>
    public int Port { get; init; }
    /// <summary>使用 LDAPS，否则先协商 StartTLS。</summary>
    public bool UseSsl { get; init; } = true;
    /// <summary>搜索根。</summary>
    public string BaseDn { get; init; } = "";
    /// <summary>只读搜索账号，留空匿名查询。</summary>
    public string BindDn { get; init; } = "";
    /// <summary>目录过滤器，必须包含账号占位符。</summary>
    public string UserFilter { get; init; } = "";
    /// <summary>目录账号属性。</summary>
    public string AccountAttr { get; init; } = "uid";
    /// <summary>目录姓名属性。</summary>
    public string NameAttr { get; init; } = "cn";
    /// <summary>目录邮件属性。</summary>
    public string EmailAttr { get; init; } = "mail";
    /// <summary>客户端标识。</summary>
    public string ClientId { get; init; } = "";
    /// <summary>企业标识。</summary>
    public string CorpId { get; init; } = "";
    /// <summary>应用标识。</summary>
    public string AgentId { get; init; } = "";
    /// <summary>授权页面。</summary>
    public string AuthorizeUrl { get; init; } = "";
    /// <summary>令牌端点。</summary>
    public string TokenUrl { get; init; } = "";
    /// <summary>身份端点。</summary>
    public string UserInfoUrl { get; init; } = "";
    /// <summary>前端回调地址。</summary>
    public string RedirectUri { get; init; } = "";
    /// <summary>授权范围。</summary>
    public string Scope { get; init; } = "";

    internal int DirectoryPort => Port == 0 ? UseSsl ? 636 : 389 : Port;
    internal static Fault Invalid() => new(ErrorCodes.ProviderConfigInvalid);

    internal static ProviderConfig Parse(string type, string json)
    {
        ProviderConfig config;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw Invalid();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in doc.RootElement.EnumerateObject())
                if (!keys.Add(p.Name) || p.Value.ValueKind == JsonValueKind.Null) throw Invalid();
            config = JsonSerializer.Deserialize<ProviderConfig>(json, JsonSerializerOptions.Web) ?? throw Invalid();
        }
        catch (JsonException) { throw Invalid(); }
        if (type == "LDAP")
        {
            if (Uri.CheckHostName(config.Host) == UriHostNameType.Unknown || config.DirectoryPort is < 1 or > 65535 ||
                string.IsNullOrWhiteSpace(config.BaseDn) || !(config.UserFilter.Contains("{account}") || config.UserFilter.Contains("{0}")) ||
                new[] { config.AccountAttr, config.NameAttr, config.EmailAttr }.Any(v => !Regex.IsMatch(v, @"\A[A-Za-z][A-Za-z0-9-]{0,63}\z")))
                throw Invalid();
        }
        else
        {
            if (type is not ("WECOM" or "DINGTALK" or "FEISHU" or "OIDC") ||
                (type == "WECOM" ? string.IsNullOrWhiteSpace(config.CorpId) || string.IsNullOrWhiteSpace(config.AgentId)
                    : string.IsNullOrWhiteSpace(config.ClientId))) throw Invalid();
            foreach (var url in new[] { config.AuthorizeUrl, config.TokenUrl, config.UserInfoUrl, config.RedirectUri })
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.IsLoopback ||
                    uri.UserInfo != "" || uri.Fragment != "" || uri.Query != "" || uri.HostNameType != UriHostNameType.Dns ||
                    !uri.Host.Contains('.') || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
                    throw Invalid();
        }
        return config;
    }

    internal static bool Public(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) return Public(ip.MapToIPv4());
        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 16) return (bytes[0] & 0xe0) == 0x20 && bytes is not [0x20, 0x02, ..] and not [0x20, 1, 0, 0, ..];
        return bytes is not ([0 or 10 or 127 or >= 224, ..] or [169, 254, ..] or [172, >= 16 and <= 31, ..] or
            [192, 168 or 0, ..] or [100, >= 64 and <= 127, ..] or [198, 18 or 19, ..] or [168, 63, 129, 16]);
    }
}
