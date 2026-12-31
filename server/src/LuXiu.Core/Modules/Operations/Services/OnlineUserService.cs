namespace LuXiu.Core;

/// <summary>在线会话管理。</summary>
public sealed class OnlineUserService(Database db, Access access, ISessions sessions, RefreshTickets tickets, TimeProvider clock, AuthService auth)
{
    private IEnumerable<(User Account, Session Session)> ValidSessions(long? tenantId = null, string? sid = null)
    {
        var tenant = access.Tenant;
        if (tenantId.HasValue && tenantId != tenant.Id) yield break;
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var candidates = sessions.Online(tenant.Id).Where(x => x.Active.OriginId == tenant.Id &&
            x.Active.TenantId == tenant.Id && x.Active.ExpiresAt > now && !x.Active.Expired(now) &&
            (sid == null || x.Active.Sid == sid));
        foreach (var batch in candidates.Chunk(256))
        {
            // 按批次复核账号和安全标记，工作台计数与在线用户列表共用同一有效性判定。
            var ids = batch.Select(x => x.UserId).Union(batch.Select(x => x.Active.EffectiveUserId)).ToArray();
            var users = db.For(tenant).Rows<User>().Where(u => ids.Contains(u.Id) && u.Status == 1)
                .Select(u => new User { Id = u.Id, Account = u.Account, SecurityStamp = u.SecurityStamp })
                .ToList().ToDictionary(u => u.Id);
            foreach (var (uid, session) in batch)
                if (users.TryGetValue(uid, out var user) && users.TryGetValue(session.EffectiveUserId, out var member) &&
                    session.Stamp == Session.ComputeStamp(tenant, tenant, user, member))
                    yield return (user, session);
        }
    }

    /// <summary>统计当前租户的有效在线会话。</summary>
    public int Count() => ValidSessions().Count();

    private IEnumerable<OnlineUser> Active(long? tenantId = null, string? sid = null)
    {
        foreach (var (user, session) in ValidSessions(tenantId, sid))
        {
            yield return new(session.Sid, user.Id, user.Account, access.Tenant.Id, access.Tenant.Name,
                DateTimeOffset.FromUnixTimeSeconds(session.LoginAt), DateTimeOffset.FromUnixTimeSeconds(session.ExpiresAt),
                user.Id == access.Origin.Id && session.Sid == auth.CurrentSessionId)
            {
                Browser = session.Client?.Browser, OperatingSystem = session.Client?.OperatingSystem,
                Ip = AuditService.MaskIp(session.Client?.Ip ?? ""),
                IpRegion = session.Client?.IpRegion, IsIntranet = session.Client?.IsIntranet
            };
        }
    }

    /// <summary>查询可管理的在线用户。</summary>
    public Page<OnlineUser> List(Query q, long? tenantId, long? userId = null, DateTimeOffset? from = null, DateTimeOffset? to = null) => q.Slice(Active(tenantId)
        .Where(u => (!userId.HasValue || u.UserId == userId) && (!from.HasValue || u.LoginAt >= from) && (!to.HasValue || u.LoginAt <= to))
        .Where(u => u.Account.Contains(q.Text, StringComparison.OrdinalIgnoreCase) ||
            u.TenantName.Contains(q.Text, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(u => u.LoginAt).ThenBy(u => u.UserId).ToList());

    /// <summary>仅披露当前租户仍有效的指定会话在登录时记录的地址。</summary>
    internal AuditAddress RevealIp(string sid)
    {
        if (string.IsNullOrWhiteSpace(sid)) throw Fault.Missing();
        var session = ValidSessions(sid: sid).Select(x => x.Session).FirstOrDefault() ?? throw Fault.Missing();
        return new(session.Client?.Ip ?? "");
    }

    /// <summary>结束非当前会话。</summary>
    public void Kick(string sid)
    {
        var row = Active(sid: sid).FirstOrDefault() ?? throw Fault.Missing();
        if (row.IsCurrent) throw new Fault(ErrorCodes.OpsSelfKick);
        tickets.Revoke(access.Tenant.Id, row.UserId, sid, "KICKED");
    }
    internal OnlineUser[] Employee(User row)
    {
        if (row.AccountType == 999 && row.Id != access.User.Id) throw Fault.Denied();
        return Active(access.Tenant.Id).Where(s => s.UserId == row.Id).ToArray();
    }

    internal void Disconnect(User row, string? sid)
    {
        if (row.Id == access.User.Id) throw new Fault(ErrorCodes.OpsSelfKick);
        if (row.AccountType != 777 && !access.Admin) throw Fault.Denied();
        var list = Employee(row);
        if (sid != null && !list.Any(s => s.Sid == sid)) throw Fault.Missing();
        foreach (var entry in list.Where(s => sid == null || s.Sid == sid))
            tickets.Revoke(access.Tenant.Id, row.Id, entry.Sid, "KICKED");
    }
    internal Page<OnlineUser> Department(UserService users, Query query, long? orgId)
    {
        var active = Active(access.Tenant.Id).ToList();
        var keys = active.Select(s => s.UserId).ToArray();
        var allowed = users.Visible("user.sessions").Where(u => keys.Contains(u.Id) && u.AccountType != 999)
            .WhereIF(orgId.HasValue, u => u.OrgId == orgId).Select(u => u.Id).ToList().ToHashSet();
        return query.Slice(active.Where(s => allowed.Contains(s.UserId) &&
            s.Account.Contains(query.Text, StringComparison.OrdinalIgnoreCase)).OrderByDescending(s => s.LoginAt).ToList());
    }
    internal OnlineUser Detail(string sid) => Active(sid: sid).FirstOrDefault() ?? throw Fault.Missing();
}
