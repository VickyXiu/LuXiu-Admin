/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed class SignedAuditLogsController(AuditService service, ManagementListService lists) : Api
{
    /// <summary>开放接口，登录审计列表。</summary>
    [HttpGet("/api/v1/open/logs/login"), OpenScope("tenant.audit.login.list")]
    public Result<Page<AuditLog>> OpenTenantAuditLoginList([FromQuery] AuditQuery query)
        { query.LogType = "LOGIN"; return Send(service.Logs(query)); }

    /// <summary>开放接口，操作审计列表。</summary>
    [HttpGet("/api/v1/open/logs/operations"), OpenScope("tenant.audit.operation.list")]
    public Result<Page<AuditLog>> OpenTenantAuditOperationList([FromQuery] AuditQuery query)
        { query.LogType = "OPERATION"; return Send(service.Logs(query)); }

    /// <summary>开放接口，登录审计详情。</summary>
    [HttpGet("/api/v1/open/logs/login/{id:long}"), OpenScope("tenant.audit.login.detail")]
    public Result<AuditLog> OpenTenantAuditLoginDetail(long id)
        { var row = service.Detail(id); return row.LogType == "LOGIN" ? Send(row) : throw Fault.Missing(); }

    /// <summary>开放接口，操作审计详情。</summary>
    [HttpGet("/api/v1/open/logs/operations/{id:long}"), OpenScope("tenant.audit.operation.detail")]
    public Result<AuditLog> OpenTenantAuditOperationDetail(long id)
        { var row = service.Detail(id); return row.LogType == "OPERATION" ? Send(row) : throw Fault.Missing(); }

    /// <summary>开放接口，导出登录审计。</summary>
    [HttpPost("/api/v1/open/logs/login/export"), OpenScope("tenant.audit.login.export"), Produces(Workbooks.Excel, "text/csv")]
    public FileContentResult OpenTenantAuditLoginExport(ExportQuery query, string? format)
        { query.LogType = "LOGIN"; query.FullIp = false; return lists.Export("audit-logs", query, format, RequestLanguage.Resolve(Request)); }

    /// <summary>开放接口，导出操作审计。</summary>
    [HttpPost("/api/v1/open/logs/operations/export"), OpenScope("tenant.audit.operation.export"), Produces(Workbooks.Excel, "text/csv")]
    public FileContentResult OpenTenantAuditOperationExport(ExportQuery query, string? format)
        { query.LogType = "OPERATION"; query.FullIp = false; return lists.Export("audit-logs", query, format, RequestLanguage.Resolve(Request)); }
}
