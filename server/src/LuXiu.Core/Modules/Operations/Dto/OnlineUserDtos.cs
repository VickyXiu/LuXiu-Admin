namespace LuXiu.Core;

/// <summary>在线账号及其当前会话。</summary>
/// <param name="Sid">会话标识。</param>
/// <param name="UserId">用户标识。</param>
/// <param name="Account">登录账号。</param>
/// <param name="TenantId">租户标识。</param>
/// <param name="TenantName">租户名称。</param>
/// <param name="LoginAt">登录时间。</param>
/// <param name="ExpiresAt">失效时间。</param>
/// <param name="IsCurrent">是否为当前会话。</param>
public record OnlineUser(string Sid, long UserId, string Account, long TenantId, string TenantName,
    DateTimeOffset LoginAt, DateTimeOffset ExpiresAt, bool IsCurrent)
{
    /// <summary>浏览器。</summary>
    public string? Browser { get; init; }
    /// <summary>操作系统。</summary>
    public string? OperatingSystem { get; init; }
    /// <summary>脱敏后的登录 IP。</summary>
    public string? Ip { get; init; }
    /// <summary>离线 IP 归属地。</summary>
    public string? IpRegion { get; init; }
    /// <summary>是否为内网或回环地址。</summary>
    public bool? IsIntranet { get; init; }
}
