/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class ReportsController
{
    /// <summary>开放接口，报表查询。</summary>
    [HttpPost("/api/v1/open/reports/{id:long}/query"), OpenScope("reports.query")]
    public Result<StaffReport> OpenReportsQuery(long id, ReportQuery input)
        => Query(id, input);
}
