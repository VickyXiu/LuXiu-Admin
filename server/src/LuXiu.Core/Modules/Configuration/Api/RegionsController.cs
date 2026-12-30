/// <summary>当前租户行政区划与级联选项。</summary>
[Route("api/v1/regions")]
public sealed class RegionsController(RegionDirectory regions) : Api
{
    /// <summary>清除本企业同步的区划，重新使用全局区划。</summary>
    [HttpPost("reset"), RequirePermission("settings.manage")]
    public Result<bool> Reset() => Send(regions.Reset());

    /// <summary>启动当前租户的高德行政区划同步，未指定层级时采用系统参数。</summary>
    [HttpPost("sync-amap"), RequirePermission("settings.manage")]
    public Result<RegionSyncStatus> SyncAmap(RegionSyncInput input) => Send(regions.SyncAmap(input, System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier));

    /// <summary>查询当前租户最近一次高德行政区划同步进度。</summary>
    [HttpGet("sync-amap/status"), RequirePermission("settings.manage")]
    public Result<RegionSyncStatus> SyncStatus() => Send(regions.SyncStatus(RequestLanguage.Resolve(Request)));

    /// <summary>按父级懒加载，省略父级时跨层级查询。</summary>
    [HttpGet]
    public Result<List<Region>> List(long? parentId, string? keyword, int? level, int? status, bool enabledOnly = false) => Send(regions.List(parentId, keyword, level, status, enabledOnly));

    /// <summary>查看区划和从省级至自身的路径。</summary>
    [HttpGet("{id:long}")]
    public Result<Region> Detail(long id) => Send(regions.Detail(id));
}
