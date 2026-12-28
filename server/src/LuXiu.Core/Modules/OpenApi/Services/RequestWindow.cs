using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>对验签成功的请求执行防重放和每应用滑动窗口限流。</summary>
public interface IRequestWindow
{
    /// <summary>一次性消费随机串，并按最近六十秒内已受理请求数判断是否放行。</summary>
    void Accept(long tenantId, string key, string nonce, int limit, long now);
}

internal sealed class MemoryRequestWindow(IMemoryCache cache) : IRequestWindow
{
    private readonly object gate = new();

    public void Accept(long tenantId, string key, string nonce, int limit, long now)
    {
        lock (gate)
        {
            var ticket = (tenantId, "open-nonce", key, nonce);
            if (cache.TryGetValue(ticket, out _)) throw new Fault(ErrorCodes.OpenReplay);
            cache.Set(ticket, true, TimeSpan.FromMinutes(10));
            var bucket = (tenantId, "open-window", key);
            var queue = cache.Get<Queue<long>>(bucket) ?? new();
            while (queue.TryPeek(out long at) && at <= now - 60000) queue.Dequeue();
            if (queue.Count >= limit) throw new Fault(ErrorCodes.OpenLimited);
            queue.Enqueue(now);
            cache.Set(bucket, queue, TimeSpan.FromMinutes(1));
        }
    }
}

internal sealed class RedisRequestWindow(IConnectionMultiplexer redis, IConfiguration cfg) : IRequestWindow
{
    private const string Script = """
        if not redis.call('SET', KEYS[1], '1', 'NX', 'PX', 600000) then return -1 end
        redis.call('ZREMRANGEBYSCORE',KEYS[2],'-inf',tonumber(ARGV[1])-60000)
        if redis.call('ZCARD',KEYS[2]) >= tonumber(ARGV[2]) then return 0 end
        redis.call('ZADD',KEYS[2],ARGV[1],ARGV[3])
        redis.call('PEXPIRE',KEYS[2],60000)
        return 1
        """;

    public void Accept(long tenantId, string key, string nonce, int limit, long now)
    {
        var prefix = cfg.RequiredText("Redis:Namespace") + ":" + tenantId + ":open:{" + key + "}:";
        var result = (long)redis.GetDatabase().ScriptEvaluate(Script,
            [prefix + "nonce:" + nonce, prefix + "window"], [now, limit, nonce]);
        if (result != 1) throw new Fault(result < 0 ? ErrorCodes.OpenReplay : ErrorCodes.OpenLimited);
    }
}

/// <summary>按应用运行模式选择请求窗口存储。</summary>
public static class RequestWindowRegistration
{
    /// <summary>多节点使用 Redis 原子脚本，单进程开发模式使用本机缓存。</summary>
    public static void AddRequestWindow(this IServiceCollection services, bool memory)
    {
        if (memory) services.AddSingleton<IRequestWindow, MemoryRequestWindow>();
        else services.AddSingleton<IRequestWindow, RedisRequestWindow>();
    }
}
