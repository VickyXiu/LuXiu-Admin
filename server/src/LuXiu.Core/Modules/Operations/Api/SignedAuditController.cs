/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class AuditController
{
    /// <summary>开放接口，登录审计列表。</summary>
    [HttpGet("/api/v1/open/system/logs/login"), OpenScope("system.log.login.list")]
    public Result<Page<AuditLog>> OpenSystemLogLoginList([FromQuery] AuditQuery query)
        { query.LogType = "LOGIN"; return Logs(query); }

    /// <summary>开放接口，操作审计列表。</summary>
    [HttpGet("/api/v1/open/system/logs/operations"), OpenScope("system.log.operation.list")]
    public Result<Page<AuditLog>> OpenSystemLogOperationList([FromQuery] AuditQuery query)
        { query.LogType = "OPERATION"; return Logs(query); }
}
