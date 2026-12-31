namespace LuXiu.Application;

internal sealed record NoticeDistribution(long NoticeId, int ContentVersion, bool Withdrawn, long[] Recipients) : IDomainEvent;

internal sealed class NoticeDistributionHandler(InboxService inbox) : IEventHandler<NoticeDistribution>
{
    public void Handle(Store store, NoticeDistribution message)
    {
        var id = message.NoticeId;
        // 与回执、撤回串行，防止延迟投递重新打开已经关闭的待办。
        store.Db.Updateable<Notice>().SetColumns(n => n.Version == n.Version)
            .Where(n => n.TenantId == store.TenantId && n.Id == id && !n.IsDeleted).ExecuteCommand();
        var row = store.Get<Notice>(id);
        if (row.ContentVersion != message.ContentVersion) return;
        if (message.Withdrawn)
        {
            if (row.Status == "WITHDRAWN") inbox.Close(store, id);
            return;
        }
        if (row.Status != "PUBLISHED") return;
        var received = store.Rows<NoticeReceipt>().Where(r => r.NoticeId == id).Select(r => r.UserId).ToList();
        inbox.Deliver(store, row, row.ReceiptMode == "NONE" ? "NOTICE_PUBLISH" : "NOTICE_RECEIPT",
            message.Recipients.Except(received));
    }
}
