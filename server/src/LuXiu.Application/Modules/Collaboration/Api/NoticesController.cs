/// <summary>公告管理与个人回执接口。</summary>
[Route("api/v1/notices")]
public sealed partial class NoticesController(NoticeService notices, ParameterService parameters, FilePreviewService previews) : Api
{
    /// <summary>分页查询管理范围内的公告。</summary>
    [HttpGet, RequirePermission("notice.view")]
    public Result<Page<Notice>> List(string? status, string? noticeType, string? priority, string? keyword, int page = 1, int pageSize = default)
    {
        var query = new Query { Page = page, Keyword = keyword };
        var maximum = parameters.MaximumPageSize;
        query.ConfigureSize(Request.Query.ContainsKey("pageSize") ? pageSize : parameters.DefaultPageSize(maximum), maximum);
        return Send(notices.List(query, false, status, noticeType, priority));
    }

    /// <summary>分页查询本人收到的公告。</summary>
    [HttpGet("mine")]
    public Result<Page<Notice>> Mine([FromQuery] Query query, string? noticeType, string? priority) => Send(notices.Mine(query, noticeType, priority, RequestLanguage.Resolve(Request)));

    /// <summary>获取可选的组织、角色和账号。</summary>
    [HttpGet("audience-options"), RequirePermission("notice.create", "notice.edit")]
    public Result<AudienceOptions> Options() => Send(notices.Options());

    /// <summary>查看公告详情，按回执模式记录阅读。</summary>
    [HttpGet("{id:long}")]
    public Result<Notice> Detail(long id) => Send(NoticeService.Translate(notices.Detail(id), RequestLanguage.Resolve(Request)));
    /// <summary>取得公告编辑原文及所有译文。</summary>
    [HttpGet("{id:long}/translations"), RequirePermission("notice.edit")]
    public Result<NoticeLanguages> Translations(long id) => Send(notices.Content(id, null));
    /// <summary>批量修订公告译文并使旧审批失效。</summary>
    [HttpPut("{id:long}/translations"), RequirePermission("notice.edit")]
    public Result<NoticeLanguages> Translations(long id, NoticeTranslationBatch input) => Send(notices.Content(id, input));

    /// <summary>保存新公告草稿。</summary>
    [HttpPost, RequirePermission("notice.create")]
    public Result<Notice> Create(NoticeInput input) => Send(notices.Save(null, input));

    /// <summary>修改草稿并更新内容版本。</summary>
    [HttpPut("{id:long}"), RequirePermission("notice.edit")]
    public Result<Notice> Update(long id, NoticeInput input) => Send(notices.Save(id, input));

    /// <summary>删除公告草稿。</summary>
    [HttpDelete("{id:long}"), RequirePermission("notice.edit")]
    public Result<bool> Delete(long id)
    {
        notices.Delete(id);
        return Done();
    }

    /// <summary>审批当前内容版本。</summary>
    [HttpPost("{id:long}/approve"), RequirePermission("notice.approve")]
    public Result<Notice> Approve(long id, NoticeRevision command)
        => Send(notices.Act(id, "approve", command.Version, command.ContentVersion));

    /// <summary>立即发布公告。</summary>
    [HttpPost("{id:long}/publish"), RequirePermission("notice.publish")]
    public Result<Notice> Publish(long id, NoticeRevision command)
        => Send(notices.Act(id, "publish", command.Version, command.ContentVersion));

    /// <summary>预约公告发布时间。</summary>
    [HttpPost("{id:long}/schedule"), RequirePermission("notice.publish")]
    public Result<Notice> Schedule(long id, NoticeSchedule command)
        => Send(notices.Act(id, "schedule", command.Version, command.ContentVersion, command.ScheduledAt));

    /// <summary>取消预约发布。</summary>
    [HttpPost("{id:long}/cancel-schedule"), RequirePermission("notice.publish")]
    public Result<Notice> CancelSchedule(long id, NoticeVersion command)
        => Send(notices.Act(id, "cancelSchedule", command.Version));

    /// <summary>撤回已发布公告。</summary>
    [HttpPost("{id:long}/withdraw"), RequirePermission("notice.withdraw")]
    public Result<Notice> Withdraw(long id, NoticeVersion command)
        => Send(notices.Act(id, "withdraw", command.Version));

    /// <summary>确认本人已阅读公告，重复确认保留首次时间。</summary>
    [HttpPost("{id:long}/confirm-receipt")]
    public Result<Notice> ConfirmReceipt(long id) => Send(notices.Detail(id, true));

    /// <summary>查询回执名单与确认人数。</summary>
    [HttpGet("{id:long}/receipts"), RequirePermission("notice.receipts.view")]
    public Result<ReceiptPage> Receipts(long id, [FromQuery] Query query) => Send(notices.Receipts(id, query));

    /// <summary>校验公告受众及附件归属后下载，无需文件中心权限。</summary>
    [HttpGet("{id:long}/attachments/{fileId:long}/download"), Produces("application/octet-stream")]
    [ProducesResponseType<FileStreamResult>(200)]
    public async Task<FileStreamResult> Download(long id, long fileId, CancellationToken token)
    {
        var download = await notices.Attachment(id, fileId, token);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(download.Stream, "application/octet-stream", download.Name);
    }

    /// <summary>预览本人受众或管理范围中的公告附件。</summary>
    [HttpGet("{id:long}/attachments/{fileId:long}/preview")]
    [Produces("image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "image/avif", "application/pdf", "text/plain")]
    [ProducesResponseType<FileStreamResult>(200)]
    public async Task<FileStreamResult> AttachmentPreview(long id, long fileId, CancellationToken token) =>
        previews.Inline(Response, await notices.Attachment(id, fileId, token, seek: true));

    /// <summary>读取新公告的生效默认值。</summary>
    [HttpGet("draft-defaults"), RequirePermission("notice.create", "notice.edit", "settings.view", "settings.manage")]
    public Result<NoticeDefaults> Defaults() => Send(notices.Defaults());

    /// <summary>更新企业公告默认值。</summary>
    [HttpPut("draft-defaults"), RequirePermission("settings.manage")]
    public Result<NoticeDefaults> Configure(NoticeDefaultsInput input) => Send(notices.Configure(input));

    /// <summary>预览新建草稿的安全正文及附件，不落库。</summary>
    [HttpPost("preview"), RequirePermission("notice.create")]
    public Result<Notice> Preview(NoticeInput input) => Send(notices.Save(null, input, true));

    /// <summary>预览修改后的公告草稿，不改变版本和审批。</summary>
    [HttpPost("{id:long}/preview"), RequirePermission("notice.edit")]
    public Result<Notice> PreviewEdit(long id, NoticeInput input) => Send(notices.Save(id, input, true));

    /// <summary>预演触达人数、分布和排除原因。</summary>
    [HttpGet("{id:long}/publish-preview"), RequirePermission("notice.publish")]
    public Result<PublishPreview> PublishPreview(long id) => Send(notices.Preview(id));

    /// <summary>仅按管理数据范围读取原稿及阅读统计，不产生回执。</summary>
    [HttpGet("{id:long}/manage"), RequirePermission("notice.view")]
    public Result<Notice> Managed(long id) => Send(notices.Managed(id));

    /// <summary>仅按已发布受众读取译文并记录首次阅读。</summary>
    [HttpGet("mine/{id:long}")]
    public Result<Notice> MineDetail(long id) => Send(NoticeService.Translate(notices.Detail(id, mineOnly: true), RequestLanguage.Resolve(Request)));

    /// <summary>本人当前未读和待确认公告数。</summary>
    [HttpGet("mine/unread-count")]
    public Result<NoticeUnread> Unread() => Send(notices.Unread());
}
