using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace LuXiu.Application;

/// <summary>通知五态及站内跳转限制。</summary>
public static class DeliveryRules
{
    /// <summary>校验通知跳转路径。</summary>
    public static bool Safe(string path) => path is "/home" or "/users" or "/tenants" or "/notices" or "/notices/mine" or "/messages" ||
        path is "/messages?category=NOTICE" or "/messages?category=APPROVAL" or "/messages?category=TENANT_EXPIRY" or
            "/messages?category=SECURITY" or "/messages?category=SYSTEM" ||
        (Regex.Match(path, @"^/oa/(?:tasks\?(?:taskId|ccId)|instances\?detail)=([1-9][0-9]{0,18})\z") is { Success: true } oa &&
            long.TryParse(oa.Groups[1].Value, out _)) ||
        (Regex.Match(path, @"^/(?:users|tenants|notices(?:/mine)?)\?detail=([1-9][0-9]{0,18})\z") is { Success: true } match &&
            long.TryParse(match.Groups[1].Value, out _)) ||
        Regex.IsMatch(path, @"^/tenants\?expiryBucket=(EXPIRING_7D|EXPIRING_30D|EXPIRED|UPDATED_TODAY)\z") ||
        (Regex.IsMatch(path, @"^/notices/[1-9][0-9]{0,18}\z") && long.TryParse(path[9..], out _));

    /// <summary>回执进入收件人页面，审批和发布进入管理页面。</summary>
    internal static string NoticeTarget(string kind, long id) =>
        kind == "NOTICE_RECEIPT" ? $"/notices/mine?detail={id}" : $"/notices?detail={id}";

    /// <summary>等待、已发送和需关注的未读通知仍可标为已读。</summary>
    public static readonly Expression<Func<Notification, bool>> Unread = n => n.ReadAt == null && n.Channel == "INBOX" &&
        (n.LastResult == null || n.LastResult != "QUIET_HOURS") &&
        (n.DeliveryState == "SENT" || n.DeliveryState == "PENDING" || n.DeliveryState == "ATTENTION");

    /// <summary>判断通知状态是否为系统支持的状态。</summary>
    public static bool Known(string? value) => value is "PENDING" or "SENT" or "ATTENTION" or "READ" or "CLOSED";

    /// <summary>校验状态变更并返回新的投递状态。</summary>
    public static string Move(string from, string to) =>
        CanMove(from, to) ? to : throw new Fault(ErrorCodes.NotificationTransitionInvalid);

    /// <summary>读消息不结束业务，业务关闭后不再允许状态回退。</summary>
    public static bool CanMove(string from, string to) => (from, to) switch
    {
        ("PENDING", "SENT" or "ATTENTION" or "READ") => true,
        ("SENT" or "ATTENTION", "READ") => true,
        ("PENDING" or "SENT" or "ATTENTION" or "READ", "CLOSED") => true,
        _ => false
    };
    /// <summary>把旧版业务链接归一到单端白名单路径，保留有效的数字详情编号。</summary>
    public static string Target(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "/messages";
        if (Safe(path)) return path;
        if (path is "/t/home" or "/p/overview") return "/home";
        if (path == "/t/inbox/notices") return "/notices/mine";
        var detail = Regex.Match(path, @"^/(p/tenants|t/users|t/(?:inbox/)?notices)/([1-9][0-9]{0,18})\z");
        if (detail.Success && long.TryParse(detail.Groups[2].Value, out var id))
            return detail.Groups[1].Value switch
            {
                "p/tenants" => "/tenants?detail=" + id,
                "t/users" => "/users?detail=" + id,
                "t/inbox/notices" => NoticeTarget("NOTICE_RECEIPT", id),
                _ => "/notices/" + id
            };
        if (path is "/p/tenants" or "/t/tenants") return "/tenants";
        if (path is "/t/notices" or "/t/notices/mine") return path[2..];
        if (path is "/t/users" or "/p/users") return "/users";
        return "/messages";
    }
}
