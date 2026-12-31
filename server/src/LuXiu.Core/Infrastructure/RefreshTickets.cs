using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>刷新票据中的身份和会话绑定信息。</summary>
/// <param name="OriginId">原始身份标识。</param>
/// <param name="UserId">用户标识。</param>
/// <param name="TenantId">租户标识。</param>
/// <param name="Sid">会话标识。</param>
/// <param name="Stamp">身份状态校验标记。</param>
/// <param name="ExpiresAt">失效时间。</param>
public sealed record Ticket(long OriginId, long UserId, long TenantId, string Sid, string Stamp, long ExpiresAt);

// An authenticated, opaque ticket retains the session ID for replay detection. Only the
// digest of the current ticket is persisted, so rotation requires no growing blacklist.
/// <summary>刷新令牌签发与轮换校验。</summary>
public sealed class RefreshTickets(IDataProtectionProvider provider, TimeProvider clock, ISessions sessions, IRealtime realtime, ParameterService parameters, Lazy<ClientMetadata> client)
{
    /// <summary>刷新令牌有效秒数。</summary>
    public const int Lifetime = 7 * 24 * 60 * 60;
    private readonly IDataProtector protector = provider.CreateProtector("LuXiu.Refresh.v1");
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static Fault Invalid() => new(ErrorCodes.RefreshTokenInvalid);

    /// <summary>验证票据、有效期及当前会话。</summary>
    public (Ticket Ticket, Session Session) Validate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw new Fault(ErrorCodes.RefreshTokenRequired);
        if (raw.Length > 2048) throw Invalid();
        Ticket ticket;
        try
        {
            ticket = JsonSerializer.Deserialize<Ticket>(protector.Unprotect(raw)) ?? throw Invalid();
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException)
        {
            throw Invalid();
        }
        if (ticket.ExpiresAt <= clock.GetUtcNow().ToUnixTimeSeconds())
            throw new Fault(ErrorCodes.RefreshTokenExpired);
        var current = sessions.Find((ticket.OriginId, ticket.UserId), ticket.Sid);
        if (current == null || current.Sid != ticket.Sid) throw Invalid();
        if (current.Digest != Digest(raw))
        {
            Revoke(ticket.OriginId, ticket.UserId, ticket.Sid, "REPLAY");
            throw Invalid();
        }
        return (ticket, current);
    }

    /// <summary>签发与会话绑定的刷新令牌。</summary>
    public string Issue(Access access, string stamp, string sid, Session? expected, bool rotating, int accessLifetime)
    {
        var id = access.Origin.Id;
        var ttl = TimeSpan.FromSeconds(Lifetime);
        var ticket = new Ticket(access.OriginId, id, access.Tenant.Id, sid, stamp, (clock.GetUtcNow() + ttl).ToUnixTimeSeconds());
        var value = protector.Protect(JsonSerializer.Serialize(ticket));
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var session = new Session(sid, Digest(value), access.OriginId, access.Tenant.Id, access.User.Id, stamp,
            rotating && expected is { LoginAt: > 0 } ? expected.LoginAt : now, now + accessLifetime);
        var idle = rotating ? expected!.Idle : Seconds("auth.session_idle_minutes");
        var maximum = rotating ? expected!.Maximum : Seconds("auth.session_max_minutes");
        session = session with { Idle = idle, Maximum = maximum, LastSeen = now, Client = rotating ? expected!.Client : client.Value };
        var limit = rotating ? 0 : int.Parse(parameters.Policy("auth.session_limit"));
        while (true)
        {
            var before = sessions.Snapshot((access.OriginId, id));
            var all = Session.Read(before);
            if (expected != null && !all.Any(x => x.Sid == expected.Sid && x.Digest == expected.Digest))
            {
                if (!rotating) throw Fault.Login();
                Revoke(access.OriginId, id, sid);
                throw Invalid();
            }
            var retained = all.Where(x => x.Sid != expected?.Sid && !x.Expired(now)).Append(session)
                .OrderByDescending(x => x.LoginAt).ThenByDescending(x => x.Sid == sid).Take(limit == 0 ? int.MaxValue : limit).ToArray();
            if (!sessions.Replace((access.OriginId, id), before, retained, ttl)) continue;
            foreach (var old in all.Where(x => x.Sid != expected?.Sid && !retained.Contains(x))) realtime.Force(old.Sid, "REPLACED");
            break;
        }
        if (expected != null && !rotating && expected.TenantId == session.TenantId && expected.Stamp != session.Stamp)
            realtime.Force(expected.Sid, "PASSWORD_CHANGED");

        return value;
    }

    private long Seconds(string code) => 60L * int.Parse(parameters.Policy(code));

    internal Session Touch(long id, Session current)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var latest = current.Idle == 0 || parameters.Policy("auth.session_time_apply") == "NEXT_REQUEST";
        var idle = latest ? Seconds("auth.session_idle_minutes") : current.Idle;
        var max = latest ? Seconds("auth.session_max_minutes") : current.Maximum;
        while (true)
        {
            var before = sessions.Snapshot((current.OriginId, id));
            var all = Session.Read(before);
            var index = Array.FindIndex(all, s => s.Sid == current.Sid);
            if (index < 0) throw Fault.Login();
            var item = all[index] with { Idle = idle, Maximum = max };
            if (all[index].Expired(now) || item.Expired(now))
            {
                Revoke(current.OriginId, id, item.Sid, "EXPIRED");
                throw Fault.Login();
            }
            if (item.LastSeen >= now && item == all[index]) return current;
            all[index] = item with { LastSeen = now };
            if (sessions.Replace((current.OriginId, id), before, all, TimeSpan.FromSeconds(Lifetime))) return current with { Idle = idle, Maximum = max };
        }
    }
    internal void Trim(long tenant, int limit)
    {
        if (limit == 0) return;
        foreach (var group in sessions.Online().Where(x => x.Active.TenantId == tenant).GroupBy(x => x.UserId))
            foreach (var old in group.OrderByDescending(x => x.Active.LoginAt).Skip(limit)) Revoke(old.Active.OriginId, old.UserId, old.Active.Sid, "REPLACED");
    }
    /// <summary>撤销对应会话。</summary>
    public void Revoke(long origin, long userId, string sid, string reason = "REVOKED")
    {
        // A different login or tenant switch owns a different sid and must not be revoked.
        while (sessions.Snapshot((origin, userId)) is { } before)
        {
            var all = Session.Read(before);
            if (!all.Any(x => x.Sid == sid)) return;
            if (sessions.Replace((origin, userId), before, all.Where(x => x.Sid != sid).ToArray(), TimeSpan.FromSeconds(Lifetime)))
            {
                realtime.Force(sid, reason);
                return;
            }
        }
    }

    /// <summary>撤销停用的账号、租户及关联切换会话。</summary>
    public void Invalidate(long? userId = null, long? tenantId = null)
    {
        foreach (var (id, s) in sessions.Online())
            if (id == userId || s.EffectiveUserId == userId || s.TenantId == tenantId || s.OriginId == tenantId)
                Revoke(s.OriginId, id, s.Sid, "DISABLED");
    }
}
