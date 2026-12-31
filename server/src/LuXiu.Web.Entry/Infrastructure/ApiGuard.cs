using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Authorization;
using System.Diagnostics;

/// <summary>接口身份、权限与审计过滤器。</summary>
public sealed class ApiGuard(AuthService auth, Access access, Database db, RuntimeLogSpool spool, ParameterService parameters, Lazy<ClientMetadata> metadataSnapshot) : IAsyncActionFilter, IOrderedFilter
{
    /// <summary>执行顺序。</summary>
    public int Order => -3000;
    /// <summary>在执行接口时校验访问权限并记录审计。</summary>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var ctx = context.HttpContext;
        var metadata = ctx.GetEndpoint()!.Metadata;
        if (context.Controller is AuthController or ProfilesController or OpenAppsController or OpenDirectoryController or OpenPoliciesController or OperationsController) ctx.Response.Headers.CacheControl = "no-store";
        var path = ctx.Request.Path.Value!.ToLowerInvariant();
        if (path.StartsWith("/api/v1/oa/", StringComparison.Ordinal)) ctx.Response.Headers.CacheControl = "no-store";
        var action = context.ActionDescriptor.RouteValues["action"]!;
        var started = Stopwatch.GetTimestamp();
        var failure = 0;
        string? errorType = null;
        AuditChangeService? changes = null;
        if (context.Controller is AuditController or MonitoringController or ArchiveController or DevtoolsController) ctx.Response.Headers.CacheControl = "no-store";
        try
        {
            if (metadata.GetMetadata<OpenScopeAttribute>() != null)
            {
                ctx.Response.Headers.CacheControl = "no-store";
                if (db.Main.Actor.ActorType != ActorTypes.OpenApi) throw Fault.Denied();
            }
            else if (context.Controller is LanguagesController && metadata.GetMetadata<IAllowAnonymous>() != null &&
                     ctx.User.Identity?.IsAuthenticated == true)
                auth.Authenticate(ctx.User);
            else if (metadata.GetMetadata<IAllowAnonymous>() == null)
            {
                auth.Authenticate(ctx.User);
                if (path.TrimEnd('/') == "/api/v1/account/profile" && HttpMethods.IsPut(ctx.Request.Method) &&
                    (access.User.MustChangePassword || access.Origin.MustChangePassword)) throw new Fault(ErrorCodes.PasswordChangeRequired);
                if ((access.User.MustChangePassword || access.Origin.MustChangePassword) &&
                    path.TrimEnd('/') is not ("/api/v1/auth/me" or "/api/v1/auth/logout" or "/api/v1/account/password" or "/api/v1/account/profile"))
                    throw new Fault(ErrorCodes.PasswordChangeRequired);
                if (metadata.GetMetadata<AllowCrossTenantAttribute>() != null && !access.Super) throw Fault.Denied();
                foreach (var permission in metadata.GetOrderedMetadata<RequirePermissionAttribute>())
                    if (!permission.Any.Any(access.Permissions.Contains)) throw Fault.Denied();
            }
            // 匿名登录和词条接口在动作内根据域名或编码确定目标租户。
            var localized = context.Controller is not MonitoringController || action is not ("Health" or "Live" or "Ready");
            if (localized && access.Tenant != null) RequestLanguage.Resolve(ctx.Request);
            foreach (var page in context.ActionArguments.Values.OfType<Query>())
            {
                var maximum = parameters.MaximumPageSize;
                page.ConfigureSize(parameters, maximum);
            }
            if (metadata.GetMetadata<OpenScopeAttribute>() != null &&
                context.ActionArguments.Values.OfType<TransferInput>().FirstOrDefault() is { } batch)
                ctx.RequestServices.GetRequiredService<OpenExecutionService>().Batch(batch.UserIds);
            if (!HttpMethods.IsGet(ctx.Request.Method)) changes = db.TrackChanges();
            var result = await next();
            if (result.Result is ObjectResult { Value: Result<SignInResult> { Data.User: null } or
                Result<CallbackResult> { Data.RequiresTwoFactor: true } })
                action = "LOGIN_CHALLENGE";
            else if (context.Controller is AuthController && action is nameof(AuthController.SelectTenant) or nameof(AuthController.VerifyTotp))
                action = nameof(AuthController.Login);
            if (localized && !ctx.Response.HasStarted) RequestLanguage.Resolve(ctx.Request);
            errorType = result.Exception?.GetType().Name;
            // 探活和导入预检可在成功响应中包含本地化失败原因。
            if (!ctx.Response.HasStarted && context.Controller is ImportsController or StorageController &&
                ctx.RequestServices.GetRequiredService<IErrorMessageLocalizer>() is LocalizedErrorService { RenderedLanguage: { } rendered })
                ctx.Response.Headers.ContentLanguage = rendered;
            if (result.Exception != null) failure = Errors.Convert(result.Exception).Status;
            else if (result.Result is ObjectResult { StatusCode: int code }) failure = code;
        }
        catch (Exception ex)
        {
            errorType = ex.GetType().Name;
            failure = Errors.Convert(ex).Status;
            throw;
        }
        finally
        {
            if (!HttpMethods.IsGet(ctx.Request.Method) || failure >= 500)
            {
                var status = failure == 0 ? ctx.Response.StatusCode : failure;
                var client = metadataSnapshot.Value;
                var entry = new AuditLog
                {
                    DurationMs = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                    LogType = AuditService.Category(action.ToUpperInvariant(), status),
                    Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = access.Tenant?.Id ?? auth.RequestTenant,
                    TargetTenantId = access.Tenant?.Id ?? 0, OperatorId = access.Origin?.Id ?? 0,
                    OperatorAccount = access.Origin?.Account ?? "", Action = action == "ChangeTenant" ? "CHANGE_TENANT" : action.ToUpperInvariant(),
                    Resource = context.ActionDescriptor.RouteValues["controller"]!, RequestPath = context.RouteData.Values.ContainsKey("sid")
                        ? context.ActionDescriptor.AttributeRouteInfo?.Template ?? action : path[..Math.Min(500, path.Length)],
                    HttpMethod = ctx.Request.Method, StatusCode = status, Ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "",
                    Browser = client.Browser, OperatingSystem = client.OperatingSystem,
                    IpRegion = client.IpRegion, IsIntranet = client.IsIntranet,
                    InstanceId = OperationsService.Node, ExceptionType = errorType, ChangesJson = status < 400 ? changes?.Snapshot() : null,
                    Detail = context.ActionArguments.Values.OfType<ExportQuery>().Any(q => q.FullIp) ? "FULL_IP_EXPORT" : "{}", TraceId = Errors.Trace(ctx), CreatedAt = DateTime.UtcNow
                };
                if (entry.TenantId == 0) entry.TenantId = db.Context.Owner;
                try
                {
                    var target = entry.TenantId == db.Context.Owner ? db.Context : db.For(entry.TenantId);
                    target.Db.Insertable(entry).ExecuteCommand();
                }
                catch (Exception) when (entry.LogType == "RUNTIME") { spool.Enqueue(entry); }
            }
        }
    }
}
