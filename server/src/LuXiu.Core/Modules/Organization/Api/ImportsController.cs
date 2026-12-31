/// <summary>组织批量导入接口。</summary>
[Route("api/v1/org-imports"), RequirePermission("user.manage", "dept.manage")]
public sealed class ImportsController(OrganizationImportService service) : Api
{
    /// <summary>下载组织或账号的 Excel 或 CSV 模板。</summary>
    [HttpGet("template"), Produces("text/csv", Workbooks.Excel)]
    public FileContentResult Template(string kind, string format = "csv") => service.Template(kind, format, English);

    /// <summary>校验上传内容并返回逐行预览与一次性导入标识。</summary>
    [HttpPost("preview"), Consumes("multipart/form-data")]
    public Result<ImportPreview> Preview([FromForm] ImportUpload input)
        => Send(service.Preview(input.Kind, input.File, RequestLanguage.Resolve(Request), input.Mode));

    /// <summary>提交已预览的数据并返回新增账号的初始密码。</summary>
    [HttpPost("commit")]
    public async Task<Result<ImportResult>> Commit(ImportCommit input, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Send(await service.Commit(input, English, ct));
    }
    /// <summary>读取当前限额和交付模式。</summary>
    [HttpGet("limits")]
    public Result<ImportLimits> Limits() => Send(service.Limits());

    /// <summary>下载失败行回执，提交后仍可短期查询。</summary>
    [HttpPost("errors"), Produces("text/csv", Workbooks.Excel)]
    public FileContentResult Errors(ImportReceipt input, string format = "xlsx")
    {
        Response.Headers.CacheControl = "no-store";
        return service.Receipt(input, format);
    }
}
