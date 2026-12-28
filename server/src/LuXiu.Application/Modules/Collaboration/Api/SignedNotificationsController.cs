/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class NotificationsController
{
    /// <summary>开放接口，应用消息。</summary>
    [HttpGet("/api/v1/open/messages"), OpenScope("messages.read")]
    public Result<Page<Notification>> OpenMessagesRead([FromQuery] Query query, string? deliveryState, string? businessType, bool unreadOnly = false, string? category = null)
        => List(query, deliveryState, businessType, unreadOnly, category);
}
