/// <summary>管理列表下载。</summary>
[Route("api/v1")]
public sealed class ExportsController(ManagementListService lists) : Api
{
    /// <summary>按资源查看权限与当前数据范围导出管理列表。</summary>
    [HttpPost("exports/{resource}"), Produces(Workbooks.Excel, "text/csv")]
    public FileContentResult Export(string resource, [FromBody] ExportQuery? query, [FromQuery] string? format) =>
        lists.Export(resource, query ?? new(), format, RequestLanguage.Resolve(Request));

    /// <summary>导出筛选后的审计日志。</summary>
    [HttpPost("audit/logs/export"), RequirePermission("audit.view"), Produces(Workbooks.Excel, "text/csv")]
    public FileContentResult ExportLogs([FromBody] ExportQuery? query, [FromQuery] string? format) =>
        lists.Export("audit-logs", query ?? new(), format, RequestLanguage.Resolve(Request));
}
