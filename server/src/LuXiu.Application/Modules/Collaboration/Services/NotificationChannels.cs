using System.Net.Http.Json;

namespace LuXiu.Application;

/// <summary>渠道适配器，成功返回真，外部错误不向调用方暴露配置。</summary>
public interface INotificationChannelSender
{
    /// <summary>渠道标识。</summary>
    string Channel { get; }
    /// <summary>按单个收件人投递。</summary>
    Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null);
}

/// <summary>站内投递只保留安全路由，实际入箱由业务事务批量完成。</summary>
public sealed class InboxChannelSender : INotificationChannelSender
{
    /// <summary>站内渠道。</summary>
    public string Channel => "INBOX";

    /// <summary>确认站内目标有效。</summary>
    public Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null)
        => Task.FromResult(recipient.Status == 1 && DeliveryRules.Safe(path));

    internal static string State(string path, bool attention) => DeliveryRules.Move("PENDING",
        !attention && DeliveryRules.Safe(path) ? "SENT" : "ATTENTION");
}

/// <summary>仅向运维允许的精确来源发送回调，禁用重定向和 Cookie。</summary>
public sealed class WebhookChannelSender(RuntimeSettings settings, SecretValues secrets) : INotificationChannelSender
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });

    /// <summary>回调渠道。</summary>
    public string Channel => "WEBHOOK";

    /// <summary>发送最小通知载荷，不接收跳转、不记录地址和响应。</summary>
    public async Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null)
    {
        if (!rule.WebhookEnabled || !rule.HasWebhookUrl || rule.TenantId != settings.TenantId) return false;
        var raw = secrets.Reveal(NotificationRules.Purpose(settings.TenantId, rule.BusinessType), rule.EncryptedWebhook);
        if (!NotificationPolicy.ValidUrl(raw)) return false;
        var uri = new Uri(raw);
        settings.Refresh();
        var allowed = settings.Text("notification.allowed_webhook_origins")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!allowed.Any(origin => string.Equals(origin.TrimEnd('/'), uri.GetLeftPart(UriPartial.Authority),
            StringComparison.OrdinalIgnoreCase))) return false;
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(new { rule.BusinessType, recipientId = recipient.Id.ToString(), title, path })
        };
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        return response.IsSuccessStatusCode;
    }
}

/// <summary>统一限制渠道发送时间并归一化渠道失败状态。</summary>
public sealed class ChannelRouter(IEnumerable<INotificationChannelSender> channels, IConfiguration cfg)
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
