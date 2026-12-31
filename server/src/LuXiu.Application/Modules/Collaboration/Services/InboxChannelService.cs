namespace LuXiu.Application;

/// <summary>站内投递只保留安全路由，实际入箱由业务事务批量完成。</summary>
public sealed class InboxChannelService : INotificationChannelSender
{
    /// <summary>站内渠道。</summary>
    public string Channel => "INBOX";

    /// <summary>确认站内目标有效。</summary>
    public Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null)
        => Task.FromResult(recipient.Status == 1 && DeliveryRules.Safe(path));

    internal static string State(string path, bool attention) => DeliveryRules.Move("PENDING",
        !attention && DeliveryRules.Safe(path) ? "SENT" : "ATTENTION");
}
