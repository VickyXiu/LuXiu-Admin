/// <summary>包含业务数据与追踪标识的统一成功响应。</summary>
/// <param name="Data">业务数据。</param>
/// <param name="TraceId">用于日志联查的请求追踪标识。</param>
/// <param name="Code">响应业务码。</param>
/// <param name="Message">响应消息。</param>
public record Result<T>(T Data, string TraceId, string Code = "OK", string Message = "success");

/// <summary>统一 HTTP 响应控制器基类。</summary>
[ApiController]
public abstract class Api : ControllerBase
{
    /// <summary>判断当前请求是否使用内置英文展示文字。</summary>
    protected bool English => RequestLanguage.IsEnglish(RequestLanguage.Resolve(Request));

    /// <summary>判断请求是否创建资源。</summary>
    public static bool CreatesResource(string path) =>
        !path.StartsWith("/api/v1/account/totp/", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').Equals("/api/v1/account/verify-password", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').Equals("/api/v1/open/users/batch-transfer", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/api/v1/open/notices/", StringComparison.OrdinalIgnoreCase) &&
        !new[] { "/revoke", "/ip", "/reveal-ip", "/retry", "/render", "/retire", "/restore", "/reset", "/sync", "/sync-amap", "/merge", "/transfer", "/reset-admin-password", "/preview", "/preview-route", "/publish", "/query", "/export", "/kick", "/unlock", "/run", "/clear", "/avatar", "/trigger", "/rotate-secret" }
            .Any(suffix => path.TrimEnd('/').EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) &&
        !path.TrimEnd('/').StartsWith("/api/v1/oa/tasks/", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').StartsWith("/api/v1/oa/instances/", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/api/v1/roles/", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/api/v1/exports/", StringComparison.OrdinalIgnoreCase) &&
        !path.Contains("/auth/", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/api/v1/notifications/", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').StartsWith("/api/v1/notices/", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/api/v1/org-imports/", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').EndsWith("/test", StringComparison.OrdinalIgnoreCase) &&
        !path.TrimEnd('/').EndsWith("/reset-password", StringComparison.OrdinalIgnoreCase);

    /// <summary>封装业务数据和追踪标识，创建资源时返回 201。</summary>
    protected Result<T> Send<T>(T data)
    {
        if (Request.Method == "POST" && CreatesResource(Request.Path.Value!))
            Response.StatusCode = 201;
        return new(data, System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier);
    }

    /// <summary>返回不含业务实体的操作成功结果。</summary>
    protected Result<bool> Done() => Send(true);
}
