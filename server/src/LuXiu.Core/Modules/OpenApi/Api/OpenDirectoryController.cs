/// <summary>开放接口与调用记录接口。</summary>
[Route("api/v1/open-api"), RequirePermission("openapi.view")]
public sealed class OpenDirectoryController(OpenAppService service) : Api
{
    /// <summary>查询开放端点目录。</summary>
    [HttpGet("endpoints")]
    public Result<IReadOnlyList<OpenEndpoint>> Endpoints(bool allRealms = false) =>
        Send(service.Endpoints(English, allRealms));

    /// <summary>分页查询开放接口调用记录。</summary>
    [HttpGet("calls")]
    public Result<Page<OpenApiCallLog>> Calls([FromQuery] Query q, string? appKey, int? statusCode, string? scope,
        string? traceId, bool? reused, string? source) => Send(service.Calls(q, appKey, statusCode, scope, traceId, reused, source));

    /// <summary>按租户查看单次开放调用详情。</summary>
    [HttpGet("calls/{id:long}")]
    public Result<OpenApiCallLog> Detail(long id) => Send(service.Detail(id));

    /// <summary>查询同一开放请求的原始调用、失败重试和幂等复用。</summary>
    [HttpGet("calls/{id:long}/attempts")]
    public Result<Page<OpenApiCallLog>> Attempts(long id, [FromQuery] Query q) => Send(service.Attempts(id, q));

    /// <summary>查询开放接口的批量操作。</summary>
    [HttpGet("batches")]
    public Result<Page<OpenApiCallLog>> Batches([FromQuery] Query q, string? appKey, int? statusCode, string? scope,
        string? traceId, string? source) => Send(service.Calls(q, appKey, statusCode, scope, traceId, null, source, true));

    /// <summary>查看批次内各条操作结果。</summary>
    [HttpGet("calls/{id:long}/items")]
    public Result<Page<OpenCallItem>> Items(long id, [FromQuery] Query q) => Send(service.Items(id, q, English));
}
