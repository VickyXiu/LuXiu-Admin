namespace LuXiu.Application;

/// <summary>统一限制渠道发送时间并归一化渠道失败状态。</summary>
public sealed class NotificationChannelService(IEnumerable<INotificationChannelSender> channels, IConfiguration cfg)
{
    private readonly Dictionary<string, INotificationChannelSender> senders =
        channels.GroupBy(s => s.Channel).ToDictionary(g => g.Key, g => g.Last());

    /// <summary>投递到指定渠道，不透传第三方异常。</summary>
    public async Task<string> Send(NotificationRule rule, string channel, User recipient, string title,
        string path, CancellationToken cancellation, string? body = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        if (channel != "EMAIL") timeout.CancelAfter(cfg.Number("Notifications:ChannelTimeoutMs"));
        try
        {
            if (await senders[channel].SendAsync(rule, recipient, title, path, timeout.Token, body)) return "SENT";
        }
        catch (Exception) when (!cancellation.IsCancellationRequested) { /* 仅持久化失败状态。 */ }
        return "ATTENTION";
    }
}
