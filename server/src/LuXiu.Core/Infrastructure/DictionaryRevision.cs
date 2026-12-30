using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>字典缓存版本管理。</summary>
public interface IDictionaryRevision
{
    /// <summary>缓存版本号。</summary>
    long Revision => Read(Store.System);
    /// <summary>指定租户的缓存版本。</summary>
    long Read(long tenant);
    /// <summary>当前全局与租户修订号。</summary>
    string Stamp(long tenant) => $"{Read(Store.System)}:{(tenant == Store.System ? 0 : Read(tenant))}";
    /// <summary>使当前缓存版本失效。</summary>
    void Invalidate(long tenant = Store.System);
}

/// <summary>跨节点共享的字典缓存版本。</summary>
public sealed class RedisRevision(IConnectionMultiplexer redis, IConfiguration cfg) : IDictionaryRevision
{
    private string Key(long tenant) => cfg.RequiredText("Redis:Namespace") +
        (tenant == Store.System ? ":rev:global" : $":rev:tenant:{tenant}");
    /// <summary>缓存版本号。</summary>
    public long Read(long tenant) => (long?)redis.GetDatabase().StringGet(Key(tenant)) ?? 0;
    /// <summary>递增 Redis 中的版本号。</summary>
    public void Invalidate(long tenant = Store.System) => redis.GetDatabase().StringIncrement(Key(tenant));
}

/// <summary>单进程字典缓存版本。</summary>
public sealed class MemoryRevision : IDictionaryRevision
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long, long> revisions = new();
    /// <summary>缓存版本号。</summary>
    public long Read(long tenant) => revisions.GetValueOrDefault(tenant);
    /// <summary>递增内存版本号。</summary>
    public void Invalidate(long tenant = Store.System) => revisions.AddOrUpdate(tenant, 1, (_, n) => n + 1);
}
