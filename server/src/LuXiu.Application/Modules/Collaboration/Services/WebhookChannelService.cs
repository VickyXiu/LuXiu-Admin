using System.Net.Http.Json;

namespace LuXiu.Application;

/// <summary>仅向运维允许的精确来源发送回调，禁用重定向和 Cookie。</summary>
public sealed class WebhookChannelService(RuntimeSettingService settings, SecretValueService secrets, IHttpClientFactory clients) : INotificationChannelSender
{
    internal const string ClientName = "notification-webhook";

    /// <summary>回调渠道。</summary>
    public string Channel => "WEBHOOK";

    /// <summary>发送最小通知载荷，不接收跳转、不记录地址和响应。</summary>
    public async Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null)
    {
        if (!rule.WebhookEnabled || !rule.HasWebhookUrl || rule.TenantId != settings.TenantId) return false;
        var raw = secrets.Reveal(NotificationRuleService.Purpose(settings.TenantId, rule.BusinessType), rule.EncryptedWebhook);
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
        using var client = clients.CreateClient(ClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        return response.IsSuccessStatusCode;
    }
}
