/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class WorkbenchController
{
    /// <summary>开放接口，企业总览。</summary>
    [HttpGet("/api/v1/open/overview"), OpenScope("system.tenant.overview")]
    public Result<WorkSummary> OpenSystemTenantOverview()
        => Summary();
}
