/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class FilesController
{
    /// <summary>开放接口，文件列表。</summary>
    [HttpGet("/api/v1/open/files"), OpenScope("tenant.file.list")]
    public Result<Page<FileObject>> OpenTenantFileList([FromQuery] Query query, string? bizType, long? orgId, long? ownerUserId)
        => List(query, bizType, orgId, ownerUserId);

    /// <summary>开放接口，回收站。</summary>
    [HttpGet("/api/v1/open/files/trash"), OpenScope("tenant.file.trash")]
    public Result<Page<FileObject>> OpenTenantFileTrash([FromQuery] Query query, string? bizType, long? orgId, long? ownerUserId)
        => Trash(query, bizType, orgId, ownerUserId);

    /// <summary>开放接口，上传文件。</summary>
    [HttpPost("/api/v1/open/files"), OpenScope("tenant.file.upload"), Consumes("multipart/form-data")]
    public Task<Result<FileObject>> OpenTenantFileUpload([FromForm] FileUpload input, CancellationToken ct)
        => Upload(input, ct);

    /// <summary>开放接口，下载文件。</summary>
    [HttpGet("/api/v1/open/files/{id:long}/download"), OpenScope("tenant.file.download"), Produces("application/octet-stream")]
    [ProducesResponseType<FileStreamResult>(200)]
    public Task<FileStreamResult> OpenTenantFileDownload(long id, CancellationToken token)
        => Download(id, token);

    /// <summary>开放接口，转交文件。</summary>
    [HttpPut("/api/v1/open/files/{id:long}/department"), OpenScope("tenant.file.transfer")]
    public Result<FileObject> OpenTenantFileTransfer(long id, FileTransfer input)
        => Transfer(id, input);

    /// <summary>开放接口，删除文件。</summary>
    [HttpDelete("/api/v1/open/files/{id:long}"), OpenScope("tenant.file.remove")]
    public Result<bool> OpenTenantFileRemove(long id)
        => Delete(id);

    /// <summary>开放接口，恢复文件。</summary>
    [HttpPost("/api/v1/open/files/{id:long}/restore"), OpenScope("tenant.file.restore")]
    public Result<int> OpenTenantFileRestore(long id)
        => Restore(id);

    /// <summary>开放接口，清除文件。</summary>
    [HttpDelete("/api/v1/open/files/{id:long}/purge"), OpenScope("tenant.file.purge")]
    public Result<int> OpenTenantFilePurge(long id)
        => Purge(id);
}
