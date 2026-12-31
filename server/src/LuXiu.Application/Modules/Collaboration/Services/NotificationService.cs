using static LuXiu.Application.DeliveryRules;

namespace LuXiu.Application;

/// <summary>个人通知与未读计数。</summary>
public sealed class NotificationService(Access access, IRealtime realtime)
{
    private Store Current => access.Current;
    private ISugarQueryable<Notification> Mine() => Current.Rows<Notification>().Where(n => n.RecipientId == access.User.Id &&
        n.Channel == "INBOX" && (n.LastResult == null || n.LastResult != "QUIET_HOURS"));

    /// <summary>统计本人未读通知。</summary>
    public int Count() => Mine().Count(Unread);

    /// <summary>分页查询本人通知。</summary>
    public Page<Notification> List(Query query, string? deliveryState, string? businessType, bool unreadOnly, string? category)
    {
        if (!string.IsNullOrEmpty(deliveryState) && !Known(deliveryState) ||
            !string.IsNullOrEmpty(businessType) && !NotificationPolicy.Types.Contains(businessType) && !InboxService.ApprovalTypes.Contains(businessType))
            throw new Fault(ErrorCodes.NotificationFilterInvalid);
        query.SortOrder ??= "desc";
        var key = query.Text;
        var result = query.Read(Filter(Mine(), category).WhereIF(key != "", n => n.Title.Contains(key) || n.Summary.Contains(key)).WhereIF(unreadOnly, Unread)
            .WhereIF(!string.IsNullOrEmpty(deliveryState), n => n.DeliveryState == deliveryState)
            .WhereIF(!string.IsNullOrEmpty(businessType), n => n.BusinessType == businessType));
        foreach (var item in result.Items)
        {
            item.TargetPath = DeliveryRules.Target(item.TargetPath);
        }
        return result;
    }

    /// <summary>标记指定通知或全部通知为已读。</summary>
    public ReadResult Read(long? id, string? category = null)
    {
        if (id.HasValue && !Mine().Any(n => n.Id == id)) throw Fault.Missing();
        var now = DateTime.UtcNow;
        var actor = Current.Actor;
        var update = Current.Db.Updateable<Notification>()
            .SetColumns(n => new Notification { DeliveryState = "READ", ReadAt = now, UpdatedAt = now,
                UpdatedBy = actor.Id, UpdatedByType = actor.ActorType, UpdatedByName = actor.Name, Version = n.Version + 1 })
            .Where(n => n.TenantId == Current.TenantId && !n.IsDeleted && n.RecipientId == access.User.Id)
            .Where(Unread);
        if (id is long target) update.Where(n => n.Id == target);
        if (!string.IsNullOrEmpty(category))
        {
            var types = Types(category);
            if (types.Length == 0) return new(0);
            update.Where(n => types.Contains(n.BusinessType));
        }
        var updated = update.ExecuteCommand();
        if (updated > 0) realtime.Changed(Current, [access.User.Id], pending: false);
        return new(updated);
    }
    private static readonly Dictionary<string, string[]> Categories = new()
    {
        ["NOTICE"] = ["NOTICE_RECEIPT"], ["APPROVAL"] = ["NOTICE_APPROVAL", "NOTICE_PUBLISH", .. InboxService.ApprovalTypes],
        ["TENANT_EXPIRY"] = ["TENANT_EXPIRY"], ["SECURITY"] = ["SYSTEM_ALERT"], ["SYSTEM"] = []
    };
    internal static string Category(string kind) => Categories.FirstOrDefault(c => c.Value.Contains(kind)).Key ?? "SYSTEM";
    private static string[] Types(string category) => Categories.GetValueOrDefault(category) ?? throw new Fault(ErrorCodes.NotificationFilterInvalid);
    private static ISugarQueryable<Notification> Filter(ISugarQueryable<Notification> query, string? category)
    {
        if (string.IsNullOrEmpty(category)) return query;
        var types = Types(category);
        return types.Length == 0 ? query.Where(n => false) : query.Where(n => types.Contains(n.BusinessType));
    }
    internal UnreadSummary Summary()
    {
        var amounts = Categories.Keys.ToDictionary(c => c, _ => 0);
        foreach (var group in Mine().Where(Unread).GroupBy(n => n.BusinessType)
            .Select(n => new { n.BusinessType, Total = SqlFunc.AggregateCount(n.Id) }).ToList())
            amounts[Category(group.BusinessType)] += group.Total;
        return new(amounts.Values.Sum()) { ByCategory = amounts };
    }
}
