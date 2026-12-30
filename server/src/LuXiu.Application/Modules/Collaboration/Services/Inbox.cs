namespace LuXiu.Application;

/// <summary>租户业务通知投递与办结管理。</summary>
public class Inbox(IRealtime realtime, TimeProvider clock, NotificationTemplateService templates) : ILockNotification, IExpiryQueue
{
    internal static readonly string[] ApprovalTypes = ["OA_APPROVAL", "OA_CC", "OA_RETURN", "OA_FINISHED", "OA_REMINDER"];

    // OA 办理提醒只走站内通道。通知的已读状态与审批任务的办理状态相互独立。
    internal void ApprovalEvents(Store store, OaInstance instance, List<OaTask> opened, List<OaCc> copies,
        List<long> closed, IEnumerable<OaTask> reminders, string? returnedTo)
    {
        HashSet<long> recipients = [];
        List<Notification> messages = [];
        if (closed.Count > 0)
        {
            var tenant = store.Owner;
            var now = clock.GetUtcNow().UtcDateTime;
            var actor = store.Actor;
            var affected = store.Rows<Notification>().Where(n => !n.BusinessClosed && closed.Contains(n.BusinessId) &&
                (n.BusinessType == "OA_APPROVAL" || n.BusinessType == "OA_REMINDER" || n.BusinessType == "OA_RETURN"))
                .Select(n => n.RecipientId).ToList();
            recipients.UnionWith(affected);
            store.Db.Updateable<Notification>().SetColumns(n => new Notification
            {
                DeliveryState = "CLOSED", BusinessClosed = true, ClosedAt = now, UpdatedAt = now, UpdatedBy = actor.Id,
                UpdatedByType = actor.ActorType, UpdatedByName = actor.Name, Version = n.Version + 1
            }).Where(n => n.TenantId == tenant && !n.IsDeleted && !n.BusinessClosed && closed.Contains(n.BusinessId) &&
                (n.BusinessType == "OA_APPROVAL" || n.BusinessType == "OA_REMINDER" || n.BusinessType == "OA_RETURN")).ExecuteCommand();
        }
        void Notify(long uid, string kind, long id, int version, string path, string step)
        {
            if (!DeliveryRules.Safe(path)) throw new Fault(ErrorCodes.NotificationTargetInvalid);
            recipients.Add(uid);
            messages.Add(new Notification
            {
                RecipientId = uid, BusinessId = id, BusinessVersion = version, BusinessType = kind,
                Title = instance.Title, Summary = $"{instance.SerialNo} · {instance.InitiatorName} · {step}",
                TargetPath = path, Channel = "INBOX", DeliveryState = InboxChannelSender.State(path, false)
            });
        }
        foreach (var task in opened)
            Notify(task.AssigneeId, returnedTo == task.NodeKey ? "OA_RETURN" : "OA_APPROVAL",
                task.Id, task.Version, $"/oa/tasks?taskId={task.Id}", task.NodeName);
        foreach (var task in reminders)
            Notify(task.AssigneeId, "OA_REMINDER", task.Id, task.Version, $"/oa/tasks?taskId={task.Id}", task.NodeName);
        foreach (var cc in copies)
            Notify(cc.RecipientId, "OA_CC", cc.Id, cc.Version, $"/oa/tasks?ccId={cc.Id}", instance.ProcessName);
        if (instance.Status == "RETURNED" || instance.FinishedAt != null)
            Notify(instance.InitiatorId, instance.Status == "RETURNED" ? "OA_RETURN" : "OA_FINISHED", instance.Id,
                instance.Version, $"/oa/instances?detail={instance.Id}", instance.ProcessName);
        store.AddRange(messages);
        if (recipients.Count > 0) store.AfterCommit(() => realtime.Changed(store, recipients.ToArray()));
    }

    internal void ReadCopy(Store store, OaCc cc)
    {
        var tenant = store.Owner;
        var uid = cc.RecipientId;
        var id = cc.Id;
        var now = cc.ReadAt!.Value;
        store.Db.Updateable<Notification>()
            .SetColumns(n => new Notification { DeliveryState = "READ", ReadAt = now, UpdatedAt = now, Version = n.Version + 1 })
            .Where(n => n.TenantId == tenant && !n.IsDeleted && n.RecipientId == uid && n.BusinessType == "OA_CC" && n.BusinessId == id)
            .Where(DeliveryRules.Unread).ExecuteCommand();
        store.AfterCommit(() => realtime.Changed(store, [uid], pending: false));
    }

    // 由公告事务或出箱处理事务调用。
    /// <summary>向接收人投递业务通知。</summary>
    public void Deliver(Store store, Notice notice, string kind, IEnumerable<long> recipients, bool attention = false)
    {
        Queue(store, notice.Id, notice.ContentVersion, notice.Title, DeliveryRules.NoticeTarget(kind, notice.Id), kind, recipients, attention, notice: notice);
    }

    /// <summary>向启用中的管理员投递账号锁定提醒。</summary>
    public void Locked(Store store, User account)
    {
        var admins = store.Rows<User>().Where(u => u.Status == 1 && (u.AccountType == 888 || u.AccountType == 999))
            .Select(u => u.Id).ToList();
        Queue(store, account.Id, account.Version, $"ACCOUNT_LOCKED · {account.Account}", $"/users?detail={account.Id}", "SYSTEM_ALERT", admins, true, account: account.Account);
    }

    private bool Queue(Store store, long businessId, int version, string title, string path, string kind,
        IEnumerable<long> recipients, bool attention, string? requested = null, string? tenantName = null,
        string? deadline = null, string? account = null, Notice? notice = null)
    {
        if (!DeliveryRules.Safe(path)) throw new Fault(ErrorCodes.NotificationTargetInvalid);
        var rule = NotificationRules.Get(store, kind);
        if (rule == null)
        {
            store.AfterCommit(() => realtime.Changed(store, []));
            return false;
        }
        var ids = recipients.Distinct().ToArray();
        var now = clock.GetUtcNow();
        var deferred = NotificationPolicy.Window(rule, now).Quiet;
        var immediate = rule.Enabled && rule.InboxEnabled && requested != "EMAIL" && !deferred;
        store.AfterCommit(() => realtime.Changed(store, immediate ? ids : []));
        if (!rule.Enabled) return false;
        var channels = NotificationPolicy.Channels(rule).Where(c => requested == null ||
            c == "EMAIL" && requested != "IN_APP" || c == "INBOX" && requested != "EMAIL").ToArray();
        if (ids.Length == 0 || channels.Length == 0) return false;
        var render = templates.Prepare(store, ids, kind, title, path, tenantName, deadline, account, notice);
        store.AddRange(from recipient in ids from channel in channels
            let text = render(recipient, channel)
            let sendNow = channel == "INBOX" && immediate
            select new Notification
            {
                RecipientId = recipient, BusinessId = businessId, BusinessVersion = version,
                BusinessType = kind, Title = text.Title, Summary = text.Body, TargetPath = path, Channel = channel,
                DeliveryState = sendNow ? InboxChannelSender.State(path, attention) : "PENDING",
                LastResult = deferred ? "QUIET_HOURS" : null,
                RequiresAttention = attention,
                NextAttemptAt = sendNow ? NotificationPolicy.Next(rule, now, kind) : now.UtcDateTime
            });
        return true;
    }

    /// <summary>关闭相应业务的所有渠道及未执行的催办。</summary>
    public void Close(Store store, long noticeId, long? recipient = null)
    {
        var tenant = store.TenantId;
        var actor = store.Actor;
        var now = DateTime.UtcNow;
        var update = store.Db.Updateable<Notification>()
            .SetColumns(n => new Notification { DeliveryState = "CLOSED", BusinessClosed = true, ClosedAt = now, NextAttemptAt = null,
                UpdatedAt = now, UpdatedBy = actor.Id, UpdatedByType = actor.ActorType,
                UpdatedByName = actor.Name, Version = n.Version + 1 })
            .Where(n => n.TenantId == tenant && !n.IsDeleted && !n.BusinessClosed && n.BusinessId == noticeId &&
                (n.BusinessType == "NOTICE_APPROVAL" || n.BusinessType == "NOTICE_PUBLISH" || n.BusinessType == "NOTICE_RECEIPT"));
        if (recipient is long uid) update.Where(n => n.RecipientId == uid && n.BusinessType == "NOTICE_RECEIPT");
        var affected = store.Rows<Notification>().Where(n => n.BusinessId == noticeId && !n.BusinessClosed)
            .WhereIF(recipient.HasValue, n => n.RecipientId == recipient).Select(n => n.RecipientId).ToList();
        update.ExecuteCommand();
        store.AfterCommit(() => realtime.Changed(store, affected));
    }
    bool IExpiryQueue.Enqueue(Store store, Tenant tenant, ExpiryDelivery delivery) => store.Atomic(() =>
    {
        if (store.Rows<Notification>().Any(n => n.BusinessType == "TENANT_EXPIRY" && n.BusinessId == delivery.Id)) return true;
        var platform = store.TenantId == Store.Platform;
        var users = store.Rows<User>().Where(u => u.Status == 1).WhereIF(!platform, u => u.AccountType == 888).Select(u => u.Id).ToList();
        return Queue(store, delivery.Id, delivery.Days, $"TENANT_EXPIRY · {tenant.Name} · {delivery.Deadline:yyyy-MM-dd HH:mm} UTC",
            platform ? $"/tenants?detail={tenant.Id}" : "/messages", "TENANT_EXPIRY", users, false, delivery.Channel,
            tenant.Name, $"{delivery.Deadline:yyyy-MM-dd HH:mm} UTC");
    });

    internal void Mention(Store store, OaInstance instance, OaComment comment, long[] recipients)
    {
        if (recipients.Length == 0) return;
        var path = $"/oa/instances?detail={instance.Id}";
        store.AddRange(recipients.Select(uid => new Notification
        {
            RecipientId = uid, BusinessId = comment.Id, BusinessVersion = comment.Version, BusinessType = "OA_REMINDER",
            Title = instance.Title, Summary = $"{instance.SerialNo} · @{comment.CreatedByName}",
            TargetPath = path, Channel = "INBOX", DeliveryState = InboxChannelSender.State(path, false)
        }));
        store.AfterCommit(() => realtime.Changed(store, recipients));
    }
}
