using System.Diagnostics;

/// <summary>全局异常处理与错误响应。</summary>
public sealed class Errors(RequestDelegate next, ILogger<Errors> logger)
{
    /// <summary>读取请求追踪标识。</summary>
    public static string Trace(HttpContext ctx) => Activity.Current?.Id ?? ctx.TraceIdentifier;
    /// <summary>构造本地化错误体。</summary>
    public static ErrorBody Body(HttpContext ctx, Fault f)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        if (f.Details.TryGetValue("retryAfter", out var retry) && retry is int or long && System.Convert.ToInt64(retry) > 0)
            ctx.Response.Headers.RetryAfter = System.Convert.ToString(retry, System.Globalization.CultureInfo.InvariantCulture);
        var language = RequestLanguage.Resolve(ctx.Request);
        var localizer = ctx.RequestServices.GetRequiredService<IErrorMessageLocalizer>();
        var message = localizer.Localize(f.Code, language, f.Details);
        ctx.Response.Headers.ContentLanguage = (localizer as LocalizedErrorService)?.RenderedLanguage ?? language;
        return new(f.Code, message, f.Details, Trace(ctx));
    }
    /// <summary>将异常转换为业务错误。</summary>
    public static Fault Convert(Exception ex)
    {
        if (ex is Fault f) return f;
        if (ex.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase)) return Fault.Duplicate();
        if (ex is BadHttpRequestException badRequest) return Fault.Http(badRequest.StatusCode);
        return new Fault(ErrorCodes.InternalError);
    }
    /// <summary>捕获异常并返回统一错误体。</summary>
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
            if (!ctx.Response.HasStarted && ctx.Response.StatusCode >= 400 && ctx.Request.Path.StartsWithSegments("/api"))
                throw Fault.Http(ctx.Response.StatusCode);
        }
        catch (Exception ex) when (!ctx.Response.HasStarted)
        {
            var f = Convert(ex);
            if (f.Status >= 500) logger.LogError("Request {Trace} failed in {Type} {Stack}", Trace(ctx), ex.GetType().Name, ex.StackTrace);
            ctx.Response.StatusCode = f.Status;
            await ctx.Response.WriteAsJsonAsync(Body(ctx, f));
        }
    }
}
