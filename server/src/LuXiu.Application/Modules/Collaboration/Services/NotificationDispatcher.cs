using Microsoft.Extensions.Logging;

namespace LuXiu.Application;

/// <summary>跨节点互斥处理到期通知，发送网络请求时不占用数据库事务。</summary>
public sealed class NotificationDispatcher(Database db, IDistributedLock locks, TimeProvider clock, ChannelRouter router,
    IRealtime realtime, ILogger<NotificationDispatcher> logger, IConfiguration cfg, PlatformSettings settings)
{
    /// <summary>逐租户排空一批到期投递，异常租户不影响其他企业。</summary>
    public async Task Poll(CancellationToken cancellation)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var tenant in db.Main.Rows<Tenant>().Where(t => t.Status == 1 && (db.Context.TenantId == 0 || t.Id == db.Context.Owner) &&
            (t.ExpireTime == null || t.ExpireTime > now)).ToList())
        {
            cancellation.ThrowIfCancellationRequested();
            try { await Dispatch(db.For(tenant), cancellation); }
            catch (Exception ex) when (!cancellation.IsCancellationRequested)
            {
                logger.LogWarning("Notification dispatch failed for {Tenant}: {Type}", tenant.Id, ex.GetType().Name);
            }
        }
    }

    /// <summary>批量处理当前租户已提交的未办结投递，关闭或已读的记录不再投递。</summary>
    public async Task Dispatch(Store store, CancellationToken cancellation)
    {
        using var context = db.Enter(store);
        using var lease = locks.TryAcquire($"notification-dispatch:{store.TenantId}");
        if (lease == null) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lease.Lost);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = store.Rows<Notification>().Where(n => !n.BusinessClosed && n.ReadAt == null && n.NextAttemptAt <= now)
            .OrderBy(n => n.NextAttemptAt).Take(settings.Number("mail.delivery_batch_size")).Select(n => n.Id).ToList();
        var changed = new HashSet<long>();
        foreach (var id in ids)
        {
            linked.Token.ThrowIfCancellationRequested();
            var row = store.Get<Notification>(id);
            if (row.BusinessClosed || row.ReadAt != null || row.NextAttemptAt == null || row.NextAttemptAt > now) continue;
            var rule = NotificationRules.Get(store, row.BusinessType);
            try
            {
                if (await TrySend(store, rule, row, linked.Token) && row.Channel == "INBOX") changed.Add(row.RecipientId);
            }
            catch (Fault f) when (f.Code == ErrorCodes.VersionConflict) { /* 用户已读或业务办结优先。 */ }
        }
        if (changed.Count != 0) realtime.Changed(store, changed, pending: false);
    }

    private async Task<bool> TrySend(Store store, NotificationRule? rule, Notification row, CancellationToken cancellation)
    {
        var first = row.DeliveryState == "PENDING";
        var now = clock.GetUtcNow();
        var window = rule == null ? default : NotificationPolicy.Window(rule, now, row);
        if (rule == null || !rule.Enabled || !NotificationPolicy.Channels(rule).Contains(row.Channel) ||
            !first && !rule.ReminderEnabled)
        {
            row.NextAttemptAt = null;
            if (first)
            {
                row.BusinessClosed = true;
                row.DeliveryState = DeliveryRules.Move(row.DeliveryState, "CLOSED");
                row.ClosedAt = now.UtcDateTime;
            }
        }
        else if (window.Quiet || !first && window.Count >= rule.DailyReminderLimit)
        {
            if (first && window.Quiet) row.LastResult = "QUIET_HOURS";
            // 按本地时钟重新检查，避免夏令时切换导致窗口漂移。
            row.NextAttemptAt = now.UtcDateTime.AddMinutes(cfg.Number("Notifications:DeferredCheckMinutes"));
        }
        else
        {
            var user = store.Rows<User>().First(u => u.Id == row.RecipientId && u.Status == 1);
            var status = user == null ? "ATTENTION" :
                await router.Send(rule, row.Channel, user, row.Title, row.TargetPath, cancellation,
                    row.Channel == "EMAIL" ? row.Summary : null);
            cancellation.ThrowIfCancellationRequested();
            row.LastResult = status;
            row.DeliveryState = row.RequiresAttention == true ? "ATTENTION" : status;
            if (!first)
            {
                row.ReminderDate = window.Day;
                row.ReminderCount = window.Count + 1;
            }
            row.NextAttemptAt = status == "SENT" ? NotificationPolicy.Next(rule, now, row.BusinessType) : null;
            store.Save(row, row.Version);
            return true;
        }
        store.Save(row, row.Version);
        return false;
    }
}
