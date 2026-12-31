/// <summary>审计日志接口。</summary>
[Route("api/v1/audit"), RequirePermission("audit.view")]
public sealed partial class AuditController(AuditService service) : Api
{
    /// <summary>分页查询审计日志。</summary>
    [HttpGet("logs")]
    public Result<Page<AuditLog>> Logs([FromQuery] AuditQuery q) => Send(service.Logs(q));
    /// <summary>按追踪标识联查审计与开放接口调用记录。</summary>
    [HttpGet("correlations/{traceId}")]
    public Result<AuditTrail> Correlations(string traceId, string source = "ALL") => Send(service.Correlate(traceId, source));

    /// <summary>查看脱敏的审计详情和变更字段。</summary>
    [HttpGet("logs/{id:long}")]
    public Result<AuditLog> Detail(long id) => Send(service.DisplayDetail(id));

    /// <summary>单次披露完整来源地址并登记审计。</summary>
    [HttpPost("logs/{id:long}/ip"), RequirePermission("audit.ip")]
    public Result<AuditAddress> RevealIp(long id) => Send(new AuditAddress(service.Detail(id, true).Ip));
}
