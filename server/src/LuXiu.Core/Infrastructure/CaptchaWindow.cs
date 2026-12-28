using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>按直连来源累计签发量，首次签发确定过期时间。</summary>
public sealed class CaptchaWindow(IConfiguration cfg, IMemoryCache memory, IEnumerable<IConnectionMultiplexer> clients)
{
    private readonly object gate = new();
    private readonly IConnectionMultiplexer? redis = clients.SingleOrDefault();
    private const string Increment = """
        local n = redis.call('INCR', KEYS[1])
        if n == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end
        return n
        """;

    /// <summary>跨实例原子计数，内存模式只在本进程计数。</summary>
    public void Accept(PlatformSettings settings, string ip)
    {
        var window = settings.Number("captcha.issue_window_seconds");
        var limit = settings.Number("captcha.issue_limit");
        var key = $"{cfg["Redis:Namespace"]}:{settings.TenantId}:captcha-issue:{window}:{ip}";
        long count;
        if (redis != null)
            count = (long)redis.GetDatabase().ScriptEvaluate(Increment, [key], [window]);
        else lock (gate)
        {
            var counter = memory.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(window);
                return new Counter();
            })!;
            count = ++counter.Value;
        }
        if (count > limit) throw new Fault(ErrorCodes.TooManyRequests);
    }

    private sealed class Counter { internal long Value; }
}
