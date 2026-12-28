/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class NoticesController
{
    /// <summary>开放接口，公告列表。</summary>
    [HttpGet("/api/v1/open/notices"), OpenScope("tenant.notice.manage.list")]
    public Result<Page<Notice>> OpenTenantNoticeManageList(string? status, string? noticeType, string? priority,
        string? keyword, string? sortBy, string? sortOrder, int page = 1, int? pageSize = null)
    {
        var query = new Query { Page = page, Keyword = keyword, SortBy = sortBy, SortOrder = sortOrder };
        if (pageSize.HasValue) query.PageSize = pageSize.Value;
        query.ConfigureSize(parameters, parameters.MaximumPageSize);
        return Send(notices.List(query, false, status, noticeType, priority));
    }

    /// <summary>开放接口，公告详情。</summary>
    [HttpGet("/api/v1/open/notices/{id:long}"), OpenScope("tenant.notice.manage.detail")]
    public Result<Notice> OpenTenantNoticeManageDetail(long id)
        => Managed(id);

    /// <summary>开放接口，编辑公告。</summary>
    [HttpPatch("/api/v1/open/notices/{id:long}"), OpenScope("tenant.notice.update")]
    public Result<Notice> OpenTenantNoticeUpdate(long id, NoticeInput input)
        => Update(id, input);

    /// <summary>开放接口，发布公告。</summary>
    [HttpPost("/api/v1/open/notices/{id:long}/publish"), OpenScope("tenant.notice.publish")]
    public Result<Notice> OpenTenantNoticePublish(long id, NoticeRevision command)
        => Publish(id, command);

    /// <summary>开放接口，预约公告。</summary>
    [HttpPost("/api/v1/open/notices/{id:long}/schedule"), OpenScope("tenant.notice.schedule")]
    public Result<Notice> OpenTenantNoticeSchedule(long id, NoticeSchedule command)
        => Schedule(id, command);

    /// <summary>开放接口，取消预约。</summary>
    [HttpPost("/api/v1/open/notices/{id:long}/cancel-schedule"), OpenScope("tenant.notice.cancel")]
    public Result<Notice> OpenTenantNoticeCancel(long id, NoticeVersion command)
        => CancelSchedule(id, command);

    /// <summary>开放接口，撤回公告。</summary>
    [HttpPost("/api/v1/open/notices/{id:long}/withdraw"), OpenScope("tenant.notice.withdraw")]
    public Result<Notice> OpenTenantNoticeWithdraw(long id, NoticeVersion command)
        => Withdraw(id, command);

    /// <summary>开放接口，删除公告。</summary>
    [HttpDelete("/api/v1/open/notices/{id:long}"), OpenScope("tenant.notice.delete")]
    public Result<bool> OpenTenantNoticeDelete(long id)
        => Delete(id);

    /// <summary>开放接口，公告回执。</summary>
    [HttpGet("/api/v1/open/notices/{id:long}/receipts"), OpenScope("tenant.notice.receipts")]
    public Result<ReceiptPage> OpenTenantNoticeReceipts(long id, [FromQuery] Query query)
        => Receipts(id, query);

    /// <summary>开放接口，上传公告附件。</summary>
    [HttpPost("/api/v1/open/notices/{id:long}/attachment-files"), OpenScope("tenant.notice.upload"), Consumes("multipart/form-data")]
    public async Task<Result<FileObject>> OpenTenantNoticeUpload(long id, [FromForm] FileUpload input, [FromServices] TenantFiles files, CancellationToken ct)
        {
            var draft = notices.Managed(id);
            if (draft.Status is not ("DRAFT" or "RECONFIRM" or "APPROVED") || !notices.InRange(draft, "edit")) throw Fault.Denied();
            return Send(await files.Upload(input.File, "NOTICE_ATTACHMENT", id.ToString(), ct));
        }

    /// <summary>开放接口，下载公告附件。</summary>
    [HttpGet("/api/v1/open/inbox/notices/{id:long}/attachments/{fileId:long}/download"), OpenScope("tenant.notice.attachment.download"), Produces("application/octet-stream")]
    public FileStreamResult OpenTenantNoticeAttachmentDownload(long id, long fileId)
        => Download(id, fileId);
}
