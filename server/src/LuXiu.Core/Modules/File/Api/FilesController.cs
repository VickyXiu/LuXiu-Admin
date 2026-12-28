/// <summary>租户文件接口。</summary>
[Route("api/v1/files")]
public sealed partial class FilesController(TenantFiles files, Access access, Parameters parameters) : Api
{
    /// <summary>分页查询租户文件元数据。</summary>
    [HttpGet, RequirePermission("file.view")]
    public Result<Page<FileObject>> List([FromQuery] Query query, string? bizType, long? orgId, long? ownerUserId) => Send(files.List(query, bizType, false, orgId, ownerUserId));

    /// <summary>查看文件信息。</summary>
    [HttpGet("{id:long}"), RequirePermission("file.view")]
    public Result<FileObject> Detail(long id) => Send(files.PublicFile(id));

    /// <summary>更新文件关联的业务信息。</summary>
    [HttpPut("{id:long}"), RequirePermission("file.manage")]
    public Result<FileObject> Update(long id, FileMetadata input)
    {
        var row = files.PublicFile(id, "file.manage");
        if (input.BizType != null)
        {
            var type = TenantFiles.PublicType(input.BizType);
            if (type != row.BizType && (type == "NOTICE_ATTACHMENT" || row.BizType == "NOTICE_ATTACHMENT")) throw Fault.Denied();
            row.BizType = type;
        }
        if (input.BizId != null) row.BizId = Optional(input.BizId, 64);
        if (input.Description != null) row.Description = Optional(input.Description, 500);
        if (input.Tags != null)
        {
            if (input.Tags.Length > 30) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "tags"));
            row.Tags = input.Tags.Select(t => Required(t, 40)).Distinct().ToArray();
        }
        if (input.Visibility != null)
            row.Visibility = input.Visibility is "PRIVATE" or "ORG" or "SCOPE" ? input.Visibility : throw new Fault(ErrorCodes.FileVisibilityInvalid);
        return Send(access.Current.Save(row, input.Version));
    }

    /// <summary>上传文件并保存元数据。</summary>
    [HttpPost("upload"), RequirePermission("file.upload", "file.manage"), Consumes("multipart/form-data")]
    public async Task<Result<FileObject>> Upload([FromForm] FileUpload input, CancellationToken cancellation)
        => Send(await files.Upload(input.File, input.BizType, input.BizId, cancellation));

    /// <summary>下载当前租户的文件内容。</summary>
    [HttpGet("{id:long}/download"), RequirePermission("file.view"), Produces("application/octet-stream")]
    public FileStreamResult Download(long id)
    {
        var download = files.Download(id);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(download.Stream, "application/octet-stream", download.Name);
    }

    /// <summary>删除当前租户的文件。</summary>
    [HttpDelete("{id:long}"), RequirePermission("file.delete", "file.manage")]
    public Result<bool> Delete(long id)
    {
        files.Delete(id);
        return Done();
    }

    /// <summary>查看本企业单文件限制与预览类型。</summary>
    [HttpGet("limits"), RequirePermission("file.view", "file.manage", "file.upload")]
    public Result<FileLimits> Limits() => Send(files.Limits());

    /// <summary>查看回收站。</summary>
    [HttpGet("trash"), RequirePermission("file.view", "file.manage", "file.restore", "file.purge")]
    public Result<Page<FileObject>> Trash([FromQuery] Query query, string? bizType, long? orgId, long? ownerUserId) =>
        Send(files.List(query, bizType, true, orgId, ownerUserId));

    /// <summary>恢复单个回收站文件。</summary>
    [HttpPost("{id:long}/restore"), RequirePermission("file.restore", "file.manage")]
    public Result<int> Restore(long id) => Send(files.Restore([id]));

    /// <summary>批量恢复回收站文件。</summary>
    [HttpPost("trash/restore"), RequirePermission("file.restore", "file.manage")]
    public Result<int> RestoreBatch(FileSelection input) => Send(files.Restore(input.Ids));

    /// <summary>彻底删除已回收文件。</summary>
    [HttpDelete("{id:long}/purge"), RequirePermission("file.purge", "file.manage")]
    public Result<int> Purge(long id) => Send(files.Purge([id]));

    /// <summary>批量彻底删除已回收文件。</summary>
    [HttpDelete("trash/purge"), RequirePermission("file.purge", "file.manage")]
    public Result<int> PurgeBatch([FromBody] FileSelection input) => Send(files.Purge(input.Ids));

    /// <summary>变更文件所有者或归属组织。</summary>
    [HttpPut("{id:long}/transfer"), RequirePermission("file.transfer", "file.manage")]
    public Result<FileObject> Transfer(long id, FileTransfer input) => Send(files.Transfer(id, input));

    /// <summary>受控在线预览文件。</summary>
    [HttpGet("{id:long}/preview"), RequirePermission("file.download", "file.view", "file.manage")]
    [Produces("image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "image/avif", "application/pdf", "text/plain")]
    public FileStreamResult Preview(long id) => FilePreview.Inline(Response, files.Download(id), parameters);

    /// <summary>读取文件转交可选账号和组织。</summary>
    [HttpGet("transfer-options"), RequirePermission("file.transfer", "file.manage")]
    public Result<TransferOptions> TransferOptions() => Send(files.TransferOptions());
}
