using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using RedisRateLimiting;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>按租户、用途与运行时配置分区。单机使用框架窗口，多节点由 RedisRateLimiting 统一计数。</summary>
public sealed class RequestLimits : IDisposable, IAsyncDisposable
{
    internal readonly record struct Window(string Key, int Limit, TimeSpan Duration, bool Sliding);

    private readonly IConnectionMultiplexer? redis;
    private readonly string prefix;
    private readonly PartitionedRateLimiter<Window> limits;
    private readonly IHttpContextAccessor requests;

    /// <summary>复用业务连接，分区的创建、补充与空闲回收由框架管理。</summary>
    public RequestLimits(IConfiguration cfg, IEnumerable<IConnectionMultiplexer> clients, IHttpContextAccessor requests)
    {
        redis = clients.SingleOrDefault();
        prefix = cfg.RequiredText("Redis:Namespace");
        this.requests = requests;
        limits = PartitionedRateLimiter.Create<Window, string>(Partition);
    }

    internal Window Issuance(RuntimeSettingService settings, string source) => Create(settings.TenantId, source,
        settings.Number("captcha.issue_limit"), settings.Number("captcha.issue_window_seconds"), false);

    private Window Create(long tenant, string resource, int limit, int seconds, bool sliding)
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(resource)));
        var group = sliding ? "open" : "issue";
        return new($"{prefix}:{tenant}:quota:{group}:{seconds}:{limit}:{digest}", limit, TimeSpan.FromSeconds(seconds), sliding);
    }

    internal RateLimitPartition<string> Partition(Window window)
    {
        if (redis != null)
            return window.Sliding
                ? RedisRateLimitPartition.GetSlidingWindowRateLimiter(window.Key, _ => new()
                {
                    PermitLimit = window.Limit, Window = window.Duration, ConnectionMultiplexerFactory = () => redis
                })
                : RedisRateLimitPartition.GetFixedWindowRateLimiter(window.Key, _ => new()
                {
                    PermitLimit = window.Limit, Window = window.Duration, ConnectionMultiplexerFactory = () => redis
                });

        return window.Sliding
            ? RateLimitPartition.GetSlidingWindowLimiter(window.Key, _ => new()
            {
                PermitLimit = window.Limit, Window = window.Duration, SegmentsPerWindow = 60, QueueLimit = 0
            })
            : RateLimitPartition.GetFixedWindowLimiter(window.Key, _ => new()
            {
                PermitLimit = window.Limit, Window = window.Duration, QueueLimit = 0
            });
    }

    internal ValueTask Issue(RuntimeSettingService settings, string source, CancellationToken ct) =>
        Accept(Issuance(settings, source), ct);

    internal ValueTask Totp(long tenant, long userId, string purpose, int attempts, CancellationToken ct) =>
        Accept(Create(tenant, $"totp:{purpose}:{userId}", attempts, 60, false), ct);

    internal ValueTask Signed(long tenant, string key, int limit, CancellationToken ct) =>
        Accept(Create(tenant, key, limit, 60, true), ct);

    private async ValueTask Accept(Window window, CancellationToken ct)
    {
        using var lease = await limits.AcquireAsync(window, 1, ct);
        var headers = requests.HttpContext?.Response.Headers;
        if (!lease.IsAcquired) throw Rejected(window, lease, headers);
        if (headers == null) return;
        headers["RateLimit-Limit"] = window.Limit.ToString(CultureInfo.InvariantCulture);
        var remaining = redis == null ? limits.GetStatistics(window)?.CurrentAvailablePermits
            : lease.TryGetMetadata(RateLimitMetadataName.Remaining, out var count) ? count : (long?)null;
        if (remaining.HasValue) headers["RateLimit-Remaining"] = remaining.Value.ToString(CultureInfo.InvariantCulture);
    }

    internal static Fault Rejected(Window window, RateLimitLease lease, IHeaderDictionary? headers)
    {
        // 内置窗口返回 TimeSpan，RedisRateLimiting 返回以秒为单位的整数。
        var seconds = lease.TryGetMetadata(MetadataName.RetryAfter.Name, out var value) && value is TimeSpan delay
            ? (int)Math.Ceiling(delay.TotalSeconds)
            : lease.TryGetMetadata(RateLimitMetadataName.RetryAfter.Name, out value) && value is int retry
                ? retry : (int)window.Duration.TotalSeconds;
        seconds = Math.Max(seconds, 1);
        if (headers != null)
        {
            headers["RateLimit-Limit"] = window.Limit.ToString(CultureInfo.InvariantCulture);
            headers["RateLimit-Remaining"] = "0";
            headers["RateLimit-Reset"] = seconds.ToString(CultureInfo.InvariantCulture);
        }
        return new Fault(window.Sliding ? ErrorCodes.OpenLimited : ErrorCodes.TooManyRequests, ("retryAfter", seconds));
    }

    /// <inheritdoc/>
    public void Dispose() => limits.Dispose();

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => limits.DisposeAsync();
}
