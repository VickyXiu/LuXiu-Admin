using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using ZiggyCreatures.Caching.Fusion;

namespace LuXiu.Core;

/// <summary>业务缓存统一使用同一命名空间。版本化键隔离租户，监控仅记录内存层键名。</summary>
public sealed class BusinessCache
{
    private readonly IFusionCache cache;
    private readonly string prefix;
    private readonly ConcurrentDictionary<string, byte> local = new(StringComparer.Ordinal);

    /// <summary>通过 FusionCache 事件维护本机监控索引，不依赖内存缓存的具体实现。</summary>
    public BusinessCache(IFusionCache cache, IConfiguration cfg)
    {
        this.cache = cache;
        prefix = cfg.RequiredText("Redis:Namespace") + ":";
        cache.Events.Memory.Set += (sender, e) =>
        {
            if (e.Key.StartsWith(prefix, StringComparison.Ordinal)) local.TryAdd(e.Key, 0);
        };
        cache.Events.Memory.Remove += (sender, e) => local.TryRemove(e.Key, out _);
        cache.Events.Memory.Eviction += (sender, e) =>
        {
            if (e.Reason != EvictionReason.Replaced) local.TryRemove(e.Key, out _);
        };
    }

    internal string Key(long tenant, string suffix) => $"{prefix}{tenant}:{suffix}";

    internal IEnumerable<string> Local(long tenant, string group)
    {
        var match = Key(tenant, group);
        return local.Keys.Where(k => k.StartsWith(match, StringComparison.Ordinal));
    }

    internal T Read<T>(string key, int seconds, Func<T> factory) =>
        cache.GetOrSet<T>(key, (_, _) => factory(), options: cache.CreateEntryOptions(duration: TimeSpan.FromSeconds(seconds)));

    internal void Remove(string key) => cache.Remove(key);

    // 预览和后台任务进度是跨节点状态，Redis 模式始终读共享层，失败不能当作本机写入成功。
    private FusionCacheEntryOptions StateOptions(TimeSpan? duration = null) => cache.CreateEntryOptions(options =>
    {
        if (duration == null) options.SetDurationInfinite();
        options.SetSkipMemoryCache(cache.HasDistributedCache);
        options.ReThrowDistributedCacheExceptions = true;
        options.ReThrowSerializationExceptions = true;
        options.SkipBackplaneNotifications = true;
    }, duration);

    internal T? State<T>(string key) where T : class => cache.TryGet<T>(key, StateOptions()).GetValueOrDefault();

    internal void SaveState<T>(string key, T value, TimeSpan? duration = null) => cache.Set(key, value, StateOptions(duration));

    internal void DropState(string key) => cache.Remove(key, StateOptions());
}
