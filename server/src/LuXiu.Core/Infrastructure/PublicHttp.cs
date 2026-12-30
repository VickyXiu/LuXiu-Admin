using System.Net;
using System.Net.Sockets;

namespace LuXiu.Core;

/// <summary>外部 HTTPS 传输层。仅 OIDC 可由宿主显式授权特定内网来源。</summary>
public static class PublicHttp
{
    /// <summary>排除非公网地址，含 IPv4 映射地址。</summary>
    public static bool IsPublic(IPAddress address) => ProviderConfig.Public(address);

    /// <summary>校验与连接使用同一次 DNS 解析结果。TLS 仍使用原始主机名校验证书。</summary>
    public static SocketsHttpHandler Handler() => Create([]);

    /// <summary>内网 OIDC 仅接受宿主运维配置中的精确 HTTPS 来源，其他客户端继续只允许公网。</summary>
    public static SocketsHttpHandler OidcHandler(IConfiguration cfg)
    {
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in cfg.GetSection("Oidc:TrustedOrigins").GetChildren())
        {
            if (!Uri.TryCreate(entry.Value, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
                url.IsLoopback || url.UserInfo != "" || url.Query != "" || url.Fragment != "" || url.AbsolutePath != "/" ||
                url.HostNameType != UriHostNameType.Dns || !url.Host.Contains('.') || url.Host.Contains('*'))
                throw new InvalidOperationException("Invalid Oidc:TrustedOrigins");
            origins.Add(url.GetLeftPart(UriPartial.Authority));
        }
        return Create(origins);
    }

    internal static bool PrivateNetwork(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var bytes = ip.GetAddressBytes();
        return bytes.Length == 16 ? (bytes[0] & 0xfe) == 0xfc :
            bytes is [10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..];
    }

    private static SocketsHttpHandler Create(HashSet<string> origins) => new()
    {
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = async (ctx, ct) =>
        {
            var ips = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            var allowPrivate = ctx.InitialRequestMessage.RequestUri is { } uri &&
                origins.Contains(uri.GetLeftPart(UriPartial.Authority));
            if (ips.Length == 0 || !ips.All(ip => ProviderConfig.Public(ip) || allowPrivate && PrivateNetwork(ip)))
                throw ProviderConfig.Invalid();
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(ips, ctx.DnsEndPoint.Port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch { socket.Dispose(); throw; }
        }
    };
}
