using Microsoft.Extensions.Logging;

namespace LuXiu.Application;

/// <summary>预约公告调度。</summary>
public sealed class NoticeScheduler(Database db, TimeProvider clock, ILogger<NoticeScheduler> logger, IEventPublisher events, Inbox inbox, IConfiguration cfg, PlatformSettings settings) : INoticeSchedule
{
    /// <summary>处理到达预约时间的公告。</summary>
    public int Run(CancellationToken cancellation = default)
    {
        int errors = 0;
        var now = clock.GetUtcNow().UtcDateTime;
        var tenants = db.Main.Rows<Tenant>().Where(t => t.Status == 1 &&
            (t.ExpireTime == null || t.ExpireTime > now)).ToList();
        foreach (var tenant in tenants.Where(t => db.Context.TenantId == 0 || t.Id == db.Context.Owner))
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var store = db.For(tenant);
                using var context = db.Enter(store);
                var due = store.Rows<Notice>().Where(n => n.Status == "SCHEDULED" && n.ScheduledAt <= now)
                    .OrderBy(n => n.ScheduledAt).Take(settings.Number("notice.batch_size")).ToList();
                if (due.Count == 0) continue;
                var menus = Access.TenantMenus(db, tenant);
                foreach (var row in due)
                {
                    cancellation.ThrowIfCancellationRequested();
                    try { Dispatch(store, row, menus, now); }
                    catch (Fault f) when (f.Code == ErrorCodes.VersionConflict) { /* Another worker or cancellation won. */ }
                    catch (Exception ex) { errors++; logger.LogError("Notice {Id} dispatch failed: {Type}", row.Id, ex.GetType().Name); }
                }
            }
            catch (Exception ex) when (!cancellation.IsCancellationRequested)
            {
                errors++;
                logger.LogError("Notice schedule check failed for tenant {Id}: {Type}", tenant.Id, ex.GetType().Name);
            }
        }
        return errors;
    }

    private void Dispatch(Store store, Notice row, List<Menu> menus, DateTime now)
    {
        string Policy(string key) => Parameters.Resolve(db.Main, cfg, store, key);
        var audience = new NoticeAudience(store, Policy("notice.audience_children") == "1");
        var publishers = audience.Handlers(menus, "notice.publish", row);
        var canPublish = publishers.Contains(row.UpdatedBy) ||
            menus.Any(m => m.PermissionCode == "notice.publish") &&
            db.For(db.Main.Get<Tenant>(Store.Platform)).Rows<User>().Any(u =>
                u.Id == row.UpdatedBy && u.Status == 1 && u.AccountType == 999 && !u.MustChangePassword);
        if (NoticeFlow.CanDispatch(row, canPublish, now, Policy("notice.missed_schedule") == "AUTO"))
        {
            try
            {
                var recipients = audience.Recipients(row);
                if (row.AudienceType == "ORG" && Policy("notice.audience_mode") == "SNAPSHOT") row.RecipientSnapshot = recipients;
                Notices.Publish(store, row, recipients, now, events, inbox);
                return;
            }
            catch (Fault f) when (f.Code is ErrorCodes.NoticeAudienceInvalid or ErrorCodes.NoticeAudienceEmpty)
            {
                // An audience may disappear between scheduling and publication.
            }
        }
        store.Atomic(() =>
        {
            NoticeFlow.Reconfirm(row);
            store.Save(row, row.Version);
            inbox.Close(store, row.Id);
            inbox.Deliver(store, row, "NOTICE_PUBLISH", publishers, attention: true);
            return true;
        });
    }
}
