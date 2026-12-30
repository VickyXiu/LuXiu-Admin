/// <summary>租户报表接口。</summary>
[Route("api/v1/reports")]
public sealed partial class ReportsController(Reports reports, Access access) : Api
{
    /// <summary>查询可用数据集与可见组织。</summary>
    [HttpGet("options"), RequirePermission("report.view", "report.manage")]
    public Result<ReportOptions> Options() => Send(reports.Options(RequestLanguage.Resolve(Request)));
    /// <summary>分页查询报表定义。</summary>
    [HttpGet, RequirePermission("report.view")]
    public Result<Page<ReportDefinition>> List([FromQuery] Query q) => Send(reports.List(q));
    /// <summary>查看报表配置。</summary>
    [HttpGet("{id:long}"), RequirePermission("report.view")]
    public Result<ReportDefinition> Detail(long id) => Send(reports.Get(id));
    /// <summary>新增报表。</summary>
    [HttpPost, RequirePermission("report.manage")]
    public Result<ReportDefinition> Create(ReportInput input) => Send(reports.Save(null, input));
    /// <summary>更新报表定义。</summary>
    [HttpPut("{id:long}"), RequirePermission("report.manage")]
    public Result<ReportDefinition> Update(long id, ReportInput input) => Send(reports.Save(id, input));
    /// <summary>删除报表。</summary>
    [HttpDelete("{id:long}"), RequirePermission("report.manage")]
    public Result<bool> Delete(long id)
    {
        var row = reports.Get(id);
        row.Code = "deleted-" + id;
        access.Current.Remove(row);
        return Done();
    }
    /// <summary>按数据范围汇总并分页返回组织人员统计。</summary>
    [HttpPost("{id:long}/query"), RequirePermission("report.view")]
    public Result<StaffReport> Query(long id, ReportQuery input) => Send(reports.Query(id, input, English));
    /// <summary>按筛选条件导出全量组织人员统计。</summary>
    [HttpPost("{id:long}/export"), RequirePermission("report.view"), Produces(Workbooks.Excel, "text/csv")]
    public FileContentResult Export(long id, ReportQuery? input, string? format) =>
        reports.Export(id, input ?? new(), RequestLanguage.Resolve(Request), format);

    /// <summary>读取当前企业的报表执行预算。</summary>
    [HttpGet("limits"), RequirePermission("report.view", "report.manage")]
    public Result<ReportLimits> Limits() => Send(reports.Limits());
}
