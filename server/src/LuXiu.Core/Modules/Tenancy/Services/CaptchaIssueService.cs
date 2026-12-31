using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace LuXiu.Core;

/// <summary>在验证码生成之前，根据绑定域名或企业编码确定签发窗口。</summary>
public sealed class CaptchaIssueService(RequestLimits limits) : IRateLimiterPolicy<string>
{
    private static readonly object Key = new();

    /// <inheritdoc/>
    public RateLimitPartition<string> GetPartition(HttpContext context)
    {
        if (context.Items[Key] is not RequestLimits.Window window)
        {
            var request = context.Request;
            var entry = context.RequestServices.GetRequiredService<LoginEntryService>();
            var settings = entry.PrepareCaptcha(request.Host.Host, request.Query["tenantCode"].FirstOrDefault());
            window = limits.Issuance(settings, "captcha:" + (context.Connection.RemoteIpAddress?.ToString() ?? "local"));
            context.Items[Key] = window;
            context.Response.Headers["RateLimit-Limit"] = window.Limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return limits.Partition(window);
    }

    /// <inheritdoc/>
    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected => (rejected, _) =>
        throw RequestLimits.Rejected((RequestLimits.Window)rejected.HttpContext.Items[Key]!, rejected.Lease,
            rejected.HttpContext.Response.Headers);
}
