using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

/// <summary>工作台实时通道，连接时重新校验账号、租户、会话及身份版本。</summary>
[Authorize]
public sealed class RealtimeHub(AuthService auth, Access access) : Hub
{
    /// <summary>分组仅由已认证的服务端上下文决定。</summary>
    public override async Task OnConnectedAsync()
    {
        try
        {
            auth.Authenticate(Context.User!);
            if (access.User.MustChangePassword || access.Origin.MustChangePassword) throw Fault.Login();
            var sid = Context.User!.FindFirst("sid")!.Value;
            foreach (var group in new[] { $"session:{sid}", $"user:{access.User.Id}", $"tenant:{access.Tenant.Id}" })
                await Groups.AddToGroupAsync(Context.ConnectionId, group);
            auth.Authenticate(Context.User);
            await base.OnConnectedAsync();
        }
        catch (Fault) { Context.Abort(); }
    }
}

internal sealed class Realtime(IHubContext<RealtimeHub> hub, ISessions sessions, ILogger<Realtime> log, IConfiguration cfg) : IRealtime
{
    private readonly TimeSpan timeout = TimeSpan.FromMilliseconds(cfg.Number("Notifications:RealtimeTimeoutMs"));

    private void Push(Func<Task> send)
    {
        try { send().WaitAsync(timeout).GetAwaiter().GetResult(); }
        catch (Exception ex) { log.LogWarning("Realtime delivery failed ({Type})", ex.GetType().Name); }
    }

    public void Force(string sid, string reason) =>
        Push(() => hub.Clients.Group($"session:{sid}").SendAsync("forceLogout", new { reason }));

    public void Changed(Store store, IEnumerable<long> recipients, bool pending = true) => Push(() =>
    {
        // 同一用户可切换企业，旧连接不能继续收到原企业的通知数量。
        var users = recipients.ToHashSet();
        var targets = sessions.Online().Select(x => x.Active)
            .Where(s => s.TenantId == store.TenantId && (pending || users.Contains(s.EffectiveUserId))).ToList();
        var sends = new List<Task>();
        if (pending && targets.Count > 0)
            sends.Add(hub.Clients.Groups(targets.Select(s => $"session:{s.Sid}").ToList())
                .SendAsync("pendingChanged", new { tenantId = store.TenantId.ToString() }));
        var ids = targets.Select(s => s.EffectiveUserId).Where(users.Contains).Distinct().ToArray();
        if (ids.Length > 0)
        {
            var counts = store.Rows<Notification>().Where(DeliveryRules.Unread)
                .Where(n => ids.Contains(n.RecipientId)).GroupBy(n => n.RecipientId)
                .Select(n => new { n.RecipientId, Total = SqlSugar.SqlFunc.AggregateCount(n.Id) })
                .ToList().ToDictionary(x => x.RecipientId, x => x.Total);
            foreach (var s in targets.Where(s => users.Contains(s.EffectiveUserId)))
                sends.Add(hub.Clients.Group($"session:{s.Sid}").SendAsync("notificationChanged",
                    new { unreadCount = counts.GetValueOrDefault(s.EffectiveUserId) }));
        }
        return Task.WhenAll(sends);
    });
}
