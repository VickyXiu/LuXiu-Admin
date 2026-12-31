namespace LuXiu.Core;

using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

/// <summary>仅统计命名空间内的指定前缀与本机业务缓存，响应不包含实际键。</summary>
public sealed class CacheGroupService(IEnumerable<IConnectionMultiplexer> redis, BusinessCache cache,
    IDictionaryRevision revision, Database context, ISessions sessions, IServiceProvider services)
{
    private static readonly (string Code, string Name, string English, string Prefix, bool Clearable)[] Groups =
    [
        ("dictionary", "字典", "Dictionaries", "dict:", true), ("language", "多语言", "Translations", "lang:", true),
        ("permission", "权限", "Permissions", "permission:", true), ("session", "会话", "Sessions", "session:", false)
    ];

    private IEnumerable<string> Local(string prefix) => prefix == "session:"
        ? redis.Any() ? [] : sessions.Online().Where(s => s.Active.TenantId == context.Context.Owner)
            .Select(s => cache.Key(context.Context.Owner, prefix + s.Active.Sid))
        : cache.Local(context.Context.Owner, prefix);

    // 同一条 FusionCache 记录在本机与共享缓存中只计一次，优先展示共享层的类型和 TTL。
    private IEnumerable<(string Raw, bool Remote)> KeysFor(IDatabase? db, string prefix)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        if (db != null)
            foreach (var key in Scan(db, prefix))
                if (seen.Add(key.ToString())) yield return (key.ToString(), true);
        foreach (var key in Local(prefix))
            if (seen.Add(key)) yield return (key, false);
    }

    private IEnumerable<RedisKey> Scan(IDatabase database, string group)
    {
        var prefix = cache.Key(context.Context.Owner, group);
        if (prefix.IndexOfAny(['*', '?', '[', ']', '\\']) >= 0) throw new Fault(ErrorCodes.CacheProtected);
        foreach (var key in Server(database).Keys(database.Database, prefix + "*", pageSize: 256))
        {
            var name = key.ToString();
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name != prefix + "revision") yield return key;
        }
    }

    private static IServer Server(IDatabase database) =>
        database.Multiplexer.GetServer(database.IdentifyEndpoint() ?? throw new Fault(ErrorCodes.CacheProtected));

    internal CacheGroup[] Read(bool english)
    {
        var database = redis.SingleOrDefault()?.GetDatabase();
        return Groups.Select(g =>
        {
            try
            {
                return new CacheGroup(g.Code, english ? g.English : g.Name, KeysFor(database, g.Prefix).Count(), g.Clearable, "HEALTHY");
            }
            catch (RedisException)
            {
                return new CacheGroup(g.Code, english ? g.English : g.Name, Local(g.Prefix).Count(), g.Clearable, "DEGRADED");
            }
        }).ToArray();
    }

    internal ClearSummary Clear(string code)
    {
        var group = Groups.SingleOrDefault(g => g.Code == code && g.Clearable);
        if (!group.Clearable) throw new Fault(ErrorCodes.CacheProtected);
        var keys = KeysFor(redis.SingleOrDefault()?.GetDatabase(), group.Prefix).ToArray();
        if (code is "dictionary" or "language") revision.Invalidate(context.Context.Owner);
        foreach (var (key, _) in keys) cache.Remove(key);
        return new(keys.Length);
    }

    internal CacheSummary Summary()
    {
        var db = redis.SingleOrDefault()?.GetDatabase();
        Dictionary<string, string> Info(string section)
        {
            if (db == null || context.Context.Owner != Store.System) return [];
            try
            {
                var stats = services.GetRequiredKeyedService<IConnectionMultiplexer>("redis-stats");
                return Server(stats.GetDatabase()).Info(section).SelectMany(group => group)
                    .ToDictionary(field => field.Key, field => field.Value);
            }
            catch (Exception ex) when (ex is RedisException or RedisCommandException) { return []; }
        }
        var stats = Info("stats");
        var memory = Info("memory");
        static long? Number(Dictionary<string, string> values, string key) =>
            long.TryParse(values.GetValueOrDefault(key), out var n) ? n : null;
        var hits = Number(stats, "keyspace_hits");
        var misses = Number(stats, "keyspace_misses");
        var used = Number(memory, "used_memory");
        var max = Number(memory, "maxmemory");
        var frag = double.TryParse(memory.GetValueOrDefault("mem_fragmentation_ratio"),
            System.Globalization.CultureInfo.InvariantCulture, out var f) && double.IsFinite(f) ? f : (double?)null;
        List<CacheCommandStat> commands = [];
        foreach (var (key, value) in Info("commandstats"))
        {
            if (!key.StartsWith("cmdstat_")) continue;
            var fields = value.Split(',').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
            if (Number(fields, "calls") is long calls && Number(fields, "usec") is long us)
                commands.Add(new(key[8..], calls, us, calls == 0 ? 0 : (double)us / calls));
        }
        commands = commands.OrderByDescending(x => x.Calls).ThenBy(x => x.Name).ToList();
        if (commands.Count > 12)
        {
            long calls = commands.Skip(12).Sum(x => x.Calls), us = commands.Skip(12).Sum(x => x.Usec);
            commands = [.. commands.Take(12), new("other", calls, us, calls == 0 ? 0 : (double)us / calls)];
        }
        return new(db == null ? "InMemory" : "Redis", hits, misses, hits + misses > 0 ? hits / (double?)(hits + misses) : null,
            used, max, max > 0 && used.HasValue ? Math.Clamp((double)used.Value / max.Value, 0, 1) : null, frag, [.. commands]);
    }

    private sealed record Entry(CacheKeyItem Item, string Raw);
    private IEnumerable<Entry> Entries(string? group, string term, string? find = null)
    {
        if (!string.IsNullOrEmpty(group) && !Groups.Any(g => g.Code == group)) throw new Fault(ErrorCodes.CacheProtected);
        var db = redis.SingleOrDefault()?.GetDatabase();
        foreach (var g in Groups.Where(x => string.IsNullOrEmpty(group) || x.Code == group))
        {
            foreach (var (value, remote) in KeysFor(db, g.Prefix))
            {
                var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes($"{g.Code}:{value}")));
                if (find != null && id != find) continue;
                var suffix = remote ? value[cache.Key(context.Context.Owner, g.Prefix).Length..] : "";
                var safe = g.Clearable && System.Text.RegularExpressions.Regex.IsMatch(suffix, @"^[a-zA-Z]{1,20}$") &&
                    !System.Text.RegularExpressions.Regex.IsMatch(suffix, "token|pass|key|secret|auth", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var name = g.Prefix + (safe ? suffix : "***" + id[..8]);
                if (!name.Contains(term, StringComparison.OrdinalIgnoreCase)) continue;
                long? bytes = null, ttl = null;
                string type = "LOCAL";
                if (remote)
                {
                    var kind = db!.KeyType(value);
                    if (kind == RedisType.None) continue;
                    type = kind.ToString().ToUpperInvariant();
                    ttl = (long?)db.KeyTimeToLive(value)?.TotalSeconds ?? -1;
                    try { bytes = (long?)db.Execute("MEMORY", "USAGE", value); }
                    catch (Exception ex) when (ex is RedisException or RedisCommandException) { if (kind == RedisType.String) bytes = db.StringLength(value); }
                }
                yield return new(new(id, g.Code, name, type, bytes, ttl, g.Clearable), value);
            }
        }
    }

    internal Page<CacheKeyItem> Keys(CacheQuery q) => q.Slice(Entries(q.GroupCode, q.Text).Select(e => e.Item)
        .OrderBy(x => x.GroupCode).ThenBy(x => x.Id).ToList());
    private Entry Find(string id) => id.Length == 64 ? Entries(null, "", id).FirstOrDefault() ?? throw Fault.Missing() : throw Fault.Missing();
    internal CacheKeyDetail Detail(string id) => new(Find(id).Item, "******");
    internal ClearSummary Remove(string id)
    {
        var entry = Find(id);
        if (!entry.Item.Clearable) throw new Fault(ErrorCodes.CacheProtected);
        cache.Remove(entry.Raw);
        return new(1);
    }
}
