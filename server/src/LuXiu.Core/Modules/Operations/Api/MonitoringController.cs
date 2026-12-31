using Microsoft.AspNetCore.Authorization;

/// <summary>健康探针、受控缓存以及在线接口目录。</summary>
[Route("api/v1/ops")]
public sealed class MonitoringController(HealthProbeService probe, CacheGroupService cache, IInterfaceDocs docs) : Api
{
    /// <summary>检查数据库与缓存连通性。</summary>
    [AllowAnonymous, HttpGet("/health")]
    public Task<HealthReport> Health() => probe.Check(HttpContext.RequestAborted);

    /// <summary>查看业务缓存分组数量和清理权限。</summary>
    [HttpGet("cache/groups"), RequirePermission("ops.view")]
    public Result<CacheGroup[]> Groups() => Send(cache.Read(English));

    /// <summary>仅清除白名单业务分组，保留会话和控制键。</summary>
    [HttpPost("cache/clear"), RequirePermission("ops.manage")]
    public Result<ClearSummary> Clear(ClearGroup input) => Send(cache.Clear(input.GroupCode));

    /// <summary>查看按控制器分组的在线接口文档。</summary>
    [HttpGet("interface-docs"), RequirePermission("ops.view")]
    public Result<InterfaceGroup[]> Docs() => Send(docs.Read(English));

    /// <summary>进程存活探针。</summary>
    [AllowAnonymous, HttpGet("/health/live")]
    public object Live() => new { status = "Alive" };

    /// <summary>检查数据库与缓存就绪状态。</summary>
    [AllowAnonymous, HttpGet("/health/ready")]
    [ProducesResponseType<HealthReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<HealthReport>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthReport>> Ready()
    {
        var status = await probe.Check(HttpContext.RequestAborted);
        return StatusCode(status.Database && status.Redis ? 200 : 503, status);
    }

    /// <summary>查询缓存命中率、内存与命令耗时。</summary>
    [HttpGet("cache/summary"), RequirePermission("ops.view")]
    public Result<CacheSummary> Summary() => Send(cache.Summary());

    /// <summary>分页检索可监控的缓存键。</summary>
    [HttpGet("cache/keys"), RequirePermission("ops.view")]
    public Result<Page<CacheKeyItem>> Keys([FromQuery] CacheQuery query) => Send(cache.Keys(query));

    /// <summary>读取单键元信息与掩码。</summary>
    [HttpGet("cache/keys/{id}"), RequirePermission("ops.view")]
    public Result<CacheKeyDetail> Detail(string id) => Send(cache.Detail(id));

    /// <summary>清理一条非会话缓存。</summary>
    [HttpDelete("cache/keys/{id}"), RequirePermission("ops.manage")]
    public Result<ClearSummary> Remove(string id) => Send(cache.Remove(id));

    /// <summary>导出在线接口元数据。</summary>
    [HttpGet("interface-docs/export"), RequirePermission("ops.view")]
    [Produces("application/json"), ProducesResponseType(typeof(InterfaceGroup[]), StatusCodes.Status200OK)]
    public FileContentResult Export() => File(JsonSerializer.SerializeToUtf8Bytes(docs.Read(English), JsonSerializerOptions.Web),
        "application/json", "interfaces.json");
}
