using System.Net;
using System.Net.Sockets;

namespace LuXiu.Core;

/// <summary>仅连接公网地址的外部 HTTPS 客户端传输层。</summary>
public static class PublicHttp
{
    /// <summary>排除非公网地址，含 IPv4 映射地址。</summary>
    public static bool IsPublic(IPAddress address) => ProviderConfig.Public(address);

    /// <summary>校验与连接使用同一次 DNS 解析结果。TLS 仍使用原始主机名校验证书。</summary>
    public static SocketsHttpHandler Handler() => new()
    {
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = async (ctx, ct) =>
        {
            var ips = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            if (ips.Length == 0 || !ips.All(ProviderConfig.Public)) throw ProviderConfig.Invalid();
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
