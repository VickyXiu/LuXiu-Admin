using Microsoft.Extensions.Logging;

namespace LuXiu.Application;

/// <summary>预约公告调度。</summary>
public sealed class NoticePublishJob(Database db, TimeProvider clock, ILogger<NoticePublishJob> logger, IEventPublisher events, InboxService inbox, IConfiguration cfg, RuntimeSettingService settings) : INoticeSchedule
{
    /// <summary>处理到达预约时间的公告。</summary>
    public int Run(CancellationToken cancellation = default)
    {
        int errors = 0;
        var now = clock.GetUtcNow().UtcDateTime;
        // 调度引擎已经按租户筛选计划，宿主任务不得再次遍历、绕过企业停用状态。
        var store = db.Context;
        cancellation.ThrowIfCancellationRequested();
        try
        {
            var due = store.Rows<Notice>().Where(n => n.Status == "SCHEDULED" && n.ScheduledAt <= now)
                .OrderBy(n => n.ScheduledAt).Take(settings.Number("notice.batch_size")).ToList();
            if (due.Count == 0) return 0;
            var menus = Access.TenantMenus(db, db.Workspace(store.Owner));
            foreach (var row in due)
            {
                cancellation.ThrowIfCancellationRequested();
                try { Dispatch(store, row, menus, now); }
                catch (Fault f) when (f.Code == ErrorCodes.VersionConflict) { /* Another worker or cancellation won. */ }
                catch (Exception ex) when (!cancellation.IsCancellationRequested)
                {
                    errors++;
                    logger.LogError("Notice {Id} dispatch failed: {Type}", row.Id, ex.GetType().Name);
                }
            }
        }
        catch (Exception ex) when (!cancellation.IsCancellationRequested)
        {
            errors++;
            logger.LogError("Notice schedule check failed for tenant {Id}: {Type}", store.Owner, ex.GetType().Name);
        }
        return errors;
    }

    private void Dispatch(Store store, Notice row, List<Menu> menus, DateTime now)
    {
        string Policy(string key) => ParameterService.Resolve(db.Main, cfg, store, key);
        var audience = new NoticeAudienceService(store, Policy("notice.audience_children") == "1");
        var publishers = audience.Handlers(menus, "notice.publish", row);
        var canPublish = publishers.Contains(row.UpdatedBy) ||
            menus.Any(m => m.PermissionCode == "notice.publish") &&
            UserService.ActiveSuperAdmin(db.Main, row.UpdatedBy);
        if (NoticeFlow.CanDispatch(row, canPublish, now, Policy("notice.missed_schedule") == "AUTO"))
        {
            try
            {
                var recipients = audience.Recipients(row);
                if (row.AudienceType == "ORG" && Policy("notice.audience_mode") == "SNAPSHOT") row.RecipientSnapshot = recipients;
                NoticeService.Publish(store, row, recipients, now, events, inbox);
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
