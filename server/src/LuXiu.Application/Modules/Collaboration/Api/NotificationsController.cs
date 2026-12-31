/// <summary>站内通知接口。</summary>
[Route("api/v1/notifications")]
public sealed partial class NotificationsController(NotificationService messages) : Api
{
    /// <summary>分页查询本人站内通知。</summary>
    [HttpGet]
    public Result<Page<Notification>> List([FromQuery] Query query, string? deliveryState, string? businessType, bool unreadOnly = false, string? category = null)
        => Send(messages.List(query, deliveryState, businessType, unreadOnly, category));

    /// <summary>统计本人未读通知。</summary>
    [HttpGet("unread-count")]
    public Result<UnreadSummary> Unread() => Send(messages.Summary());

    /// <summary>将一条通知标为已读，保留未办结业务。</summary>
    [HttpPost("{id:long}/read")]
    public Result<ReadResult> Read(long id) => Send(messages.Read(id));

    /// <summary>将本人全部通知标为已读。</summary>
    [HttpPost("read-all")]
    public Result<ReadResult> ReadAll(ReadFilter? input = null, [FromQuery] string? category = null) => Send(messages.Read(null, input?.Category ?? category));
}
