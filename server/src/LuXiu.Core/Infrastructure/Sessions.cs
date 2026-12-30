using StackExchange.Redis;
using SessionOwner = (long TenantId, long UserId);
using Microsoft.Extensions.Caching.Memory;

namespace LuXiu.Core;

/// <summary>当前登录会话与身份校验摘要。</summary>
/// <param name="Sid">会话标识。</param>
/// <param name="Digest">会话校验摘要。</param>
/// <param name="OriginId">原始身份标识。</param>
/// <param name="TenantId">租户标识。</param>
/// <param name="EffectiveUserId">目标租户下生效的用户标识。</param>
/// <param name="Stamp">身份状态校验标记。</param>
/// <param name="LoginAt">登录时间。</param>
/// <param name="ExpiresAt">失效时间。</param>
public sealed record Session(string Sid, string Digest, long OriginId = 0, long TenantId = 0, long EffectiveUserId = 0,
    string Stamp = "", long LoginAt = 0, long ExpiresAt = 0)
{
    /// <summary>登录时的客户端信息。</summary>
    public ClientMetadata? Client { get; init; }
    /// <summary>最近请求时间。</summary>
    public long LastSeen { get; init; }
    /// <summary>签发时的空闲限制（秒）。</summary>
    public long Idle { get; init; }
    /// <summary>签发时的最长时限（秒）。</summary>
    public long Maximum { get; init; }
    internal bool Expired(long now) => Maximum > 0 && (LoginAt + Maximum <= now || LastSeen + Idle <= now);
    internal static Session[] Read(string? raw) => raw?.StartsWith('[') == true
        ? JsonSerializer.Deserialize<Session[]>(raw)! : Parse(raw) is { } s ? [s] : [];

    /// <summary>计算身份和租户状态的校验标记。</summary>
    public static string ComputeStamp(IWorkspace origin, IWorkspace target, User actor, User effective)
    {
        var context = string.Join(":", origin.SessionStamp, target.SessionStamp,
            actor.SecurityStamp, effective.Id, effective.SecurityStamp);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(context)));
    }

    /// <summary>将会话编码为存储值。</summary>
    public override string ToString() => JsonSerializer.Serialize(this);

    /// <summary>解析已存储的会话。</summary>
    public static Session? Parse(string? value) => value?.StartsWith('{') == true
        ? JsonSerializer.Deserialize<Session>(value) : value?.Split(':') is [var sid, var digest] ? new(sid, digest) : null;
}

/// <summary>登录会话和一次性验证码存储。</summary>
public interface ISessions
{
    /// <summary>读取指定会话。</summary>
    string? Snapshot(SessionOwner id);
    /// <summary>按会话编号匹配单个终端。</summary>
    Session? Find(SessionOwner id, string sid) => Session.Read(Snapshot(id)).FirstOrDefault(s => s.Sid == sid);
    /// <summary>列出在线会话标识。</summary>
    IReadOnlyList<SessionOwner> OnlineIds();
    /// <summary>按在线索引批量读取会话，可在读取快照前限定登录来源租户。</summary>
    IEnumerable<(long UserId, Session Active)> Online(long? originId = null)
    {
        foreach (var id in OnlineIds().Where(id => !originId.HasValue || id.TenantId == originId))
            foreach (var active in Session.Read(Snapshot(id))) yield return (id.UserId, active);
    }
    /// <summary>仅在旧值匹配时原子替换或删除会话。</summary>
    bool Replace(SessionOwner id, string? expected, Session[] next, TimeSpan ttl);
    /// <summary>限时保存验证码摘要。</summary>
    void SaveChallenge(string id, string digest, TimeSpan ttl);
    /// <summary>读取并删除验证码摘要。</summary>
    string? TakeChallenge(string id);
    /// <summary>首次使用一次性标识时原子占用，存活期内严禁重复提交。</summary>
    bool TryUse(string id, TimeSpan ttl);
}

/// <summary>Redis 共享会话和验证码存储。</summary>
public sealed class RedisSessions(IConnectionMultiplexer redis, IConfiguration cfg, TimeProvider clock) : ISessions
{
    private readonly string prefix = cfg.RequiredText("Redis:Namespace");
    private RedisKey Index => prefix + ":active-users";

    /// <summary>列出在线会话标识。</summary>
    public IReadOnlyList<SessionOwner> OnlineIds()
    {
        var db = redis.GetDatabase();
        db.SortedSetRemoveRangeByScore(Index, double.NegativeInfinity, clock.GetUtcNow().ToUnixTimeSeconds());
        return db.SortedSetRangeByRank(Index).Select(v => v.ToString().Split(':'))
            .Select(parts => (long.Parse(parts[0]), long.Parse(parts[1]))).ToArray();
    }

    /// <summary>每批最多读取 256 条会话，并跳过并发退出者。</summary>
    public IEnumerable<(long UserId, Session Active)> Online(long? originId = null)
    {
        var db = redis.GetDatabase();
        foreach (var ids in OnlineIds().Where(id => !originId.HasValue || id.TenantId == originId).Chunk(256))
        {
            var values = db.StringGet(ids.Select(Key).ToArray());
            for (int i = 0; i < ids.Length; i++)
                foreach (var active in Session.Read(values[i])) yield return (ids[i].UserId, active);
        }
    }

    private RedisKey Key(SessionOwner id) => $"{prefix}:{id.TenantId}:session:{id.UserId}";
    /// <summary>读取指定会话。</summary>
    public string? Snapshot(SessionOwner id) => redis.GetDatabase().StringGet(Key(id));
    /// <summary>原子比较并替换或删除会话。</summary>
    public bool Replace(SessionOwner id, string? expected, Session[] next, TimeSpan ttl)
    {
        var tx = redis.GetDatabase().CreateTransaction();
        var key = Key(id);
        tx.AddCondition(expected == null ? Condition.KeyNotExists(key) : Condition.StringEqual(key, expected));
        if (next.Length == 0) _ = tx.KeyDeleteAsync(key);
        else _ = tx.StringSetAsync(key, JsonSerializer.Serialize(next), ttl);
        if (next.Length == 0) _ = tx.SortedSetRemoveAsync(Index, $"{id.TenantId}:{id.UserId}");
        else _ = tx.SortedSetAddAsync(Index, $"{id.TenantId}:{id.UserId}", next.Max(x => x.ExpiresAt));
        return tx.Execute();
    }

    /// <summary>限时保存验证码摘要。</summary>
    public void SaveChallenge(string id, string digest, TimeSpan ttl) =>
        redis.GetDatabase().StringSet(prefix + ":" + id, digest, ttl);

    /// <summary>读取并删除验证码摘要。</summary>
    public string? TakeChallenge(string id) => redis.GetDatabase().StringGetDelete(prefix + ":" + id);

    /// <inheritdoc/>
    public bool TryUse(string id, TimeSpan ttl) =>
        redis.GetDatabase().StringSet(prefix + ":used:" + id, "1", ttl, when: When.NotExists);
}

/// <summary>进程内会话和验证码存储。</summary>
public sealed class MemorySessions(IMemoryCache cache, TimeProvider clock) : ISessions
{
    private readonly object gate = new();
    private readonly HashSet<SessionOwner> online = [];

    /// <summary>列出在线会话标识。</summary>
    public IReadOnlyList<SessionOwner> OnlineIds()
    {
        lock (gate)
        {
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            online.RemoveWhere(id => Session.Read(Snapshot(id)).All(x => x.ExpiresAt <= now));
            return online.ToArray();
        }
    }
    private record Entry<T>(T Value, DateTimeOffset Expires);

    private T? Read<T>(object key) where T : class =>
        cache.Get<Entry<T>>(key) is { } entry && entry.Expires > clock.GetUtcNow() ? entry.Value : null;

    /// <summary>读取指定会话。</summary>
    public string? Snapshot(SessionOwner id) => Read<string>(id);
    /// <summary>原子比较并替换或删除会话。</summary>
    public bool Replace(SessionOwner id, string? expected, Session[] next, TimeSpan ttl)
    {
        lock (gate)
        {
            if (Snapshot(id) != expected) return false;
            if (next.Length == 0) online.Remove(id);
            else online.Add(id);
            if (next.Length == 0) cache.Remove(id);
            else cache.Set(id, new Entry<string>(JsonSerializer.Serialize(next), clock.GetUtcNow() + ttl), ttl);
            return true;
        }
    }

    /// <summary>限时保存验证码摘要。</summary>
    public void SaveChallenge(string id, string digest, TimeSpan ttl) =>
        cache.Set(id, new Entry<string>(digest, clock.GetUtcNow() + ttl), ttl);

    /// <summary>读取并删除验证码摘要。</summary>
    public string? TakeChallenge(string id)
    {
        lock (gate)
        {
            var digest = Read<string>(id);
            cache.Remove(id);
            return digest;
        }
    }

    /// <inheritdoc/>
    public bool TryUse(string id, TimeSpan ttl)
    {
        var key = "used:" + id;
        lock (gate)
        {
            if (Read<string>(key) != null) return false;
            cache.Set(key, new Entry<string>("1", clock.GetUtcNow() + ttl), ttl);
            return true;
        }
    }
}
