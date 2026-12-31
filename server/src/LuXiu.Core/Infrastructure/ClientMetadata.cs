using IP2Region.Net.XDB;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using UAParser;

namespace LuXiu.Core;

/// <summary>登录客户端快照。连接地址仅供受权查询，不保存原始 User-Agent。</summary>
public sealed record ClientMetadata(string? Browser, string? OperatingSystem, string? IpRegion, bool? IsIntranet, string? Ip);

/// <summary>本地解析浏览器、系统及 IP 所在地区，不发送网络请求。</summary>
public sealed class ClientMetadataParser : IDisposable
{
    private static readonly Lazy<Parser> Agents = new(() => Parser.GetDefault(new ParserOptions
        { MatchTimeOut = TimeSpan.FromMilliseconds(50) }));
    private static readonly IPNetwork[] LocalNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("172.16.0.0/12"), IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("169.254.0.0/16"), IPNetwork.Parse("100.64.0.0/10"), IPNetwork.Parse("fc00::/7"),
        IPNetwork.Parse("fe80::/10")
    ];
    private readonly Lazy<Searcher> ipv4 = new(() => Open("ip2region_v4.xdb"));
    private readonly Lazy<Searcher> ipv6 = new(() => Open("ip2region_v6.xdb"));
    private static Searcher Open(string file) =>
        new(CachePolicy.VectorIndex, Path.Combine(AppContext.BaseDirectory, "IP2Region", file));

    /// <summary>仅处理受限长度的 UA 和连接地址，不接受客户端自报的转发头。</summary>
    public ClientMetadata Parse(string? userAgent, IPAddress? address)
    {
        ClientInfo? info = null;
        if (!string.IsNullOrWhiteSpace(userAgent) && userAgent.Length <= 512)
        {
            try { info = Agents.Value.Parse(userAgent); }
            catch (RegexMatchTimeoutException) { }
        }
        var ip = address?.ToString();
        if (address?.IsIPv4MappedToIPv6 == true) address = address.MapToIPv4();
        bool? local = null;
        string? region = null;
        if (address != null && !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any))
        {
            local = IPAddress.IsLoopback(address) || LocalNetworks.Any(network => network.Contains(address));
            if (local.Value) region = "内网";
            else
            {
                var searcher = address.AddressFamily == AddressFamily.InterNetwork ? ipv4 : ipv6;
                var result = searcher.Value.Search(address);
                if (!string.IsNullOrEmpty(result))
                    region = string.Join(" / ", result.Split('|').Take(3).Where(s => s is not ("" or "0" or "Reserved")).Distinct());
            }
        }
        return new(Field(info?.UA.ToString()), Field(info?.OS.ToString()), Field(region), local, local.HasValue ? ip : null);

        static string? Field(string? text) => string.IsNullOrWhiteSpace(text) || text.Length > 256 ? null : text;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (ipv4.IsValueCreated) ipv4.Value.Dispose();
        if (ipv6.IsValueCreated) ipv6.Value.Dispose();
    }
}
