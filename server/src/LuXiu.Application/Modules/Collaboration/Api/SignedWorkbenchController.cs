/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class WorkbenchController
{
    /// <summary>开放接口，平台租户概览。</summary>
    [HttpGet("/api/v1/open/platform/overview"), OpenScope("platform.tenant.overview")]
    public Result<WorkSummary> OpenPlatformTenantOverview()
        => Summary();
}
