using System.Diagnostics;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>并发请求共享短期探测结果，数据库和缓存分别限时。</summary>
public sealed class HealthProbe(IConfiguration cfg, IServiceScopeFactory scopes, IEnumerable<IConnectionMultiplexer> redis)
{
    private readonly object gate = new();
    private Task<HealthReport>? current;
    private readonly IConfiguration options = cfg.GetSection("Operations:Health");

    /// <summary>只返回依赖是否可用，不泄露连接信息。</summary>
    public Task<HealthReport> Check()
    {
        lock (gate)
        {
            if (current == null || current.IsCompleted && (!current.IsCompletedSuccessfully ||
                DateTime.UtcNow >= current.Result.CheckedAt.AddMilliseconds(options.Number("ResultCacheMs", 0))))
                current = Probe();
            return current;
        }
    }

    private async Task<HealthReport> Probe()
    {
        var database = CheckDatabase();
        var cache = CheckRedis();
        await Task.WhenAll(database, cache);
        var now = DateTime.UtcNow;
        using var process = Process.GetCurrentProcess();
        return new(database.Result && cache.Result ? "Healthy" : "Degraded", database.Result, cache.Result,
            (now - process.StartTime.ToUniversalTime()).TotalSeconds, now);
    }

    private async Task<bool> CheckDatabase()
    {
        try
        {
            using var scope = scopes.CreateScope();
            using var timeout = new CancellationTokenSource(options.Number("DatabaseTimeoutMs"));
            var db = scope.ServiceProvider.GetRequiredService<Database>().Main.Db;
            var connection = (System.Data.Common.DbConnection)db.Ado.Connection;
            await connection.OpenAsync(timeout.Token);
            await using var command = connection.CreateCommand();
            command.CommandText = db.CurrentConnectionConfig.DbType == DbType.Oracle ? "SELECT 1 FROM dual" : "SELECT 1";
            return Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token)) == 1;
        }
        catch (Exception) { return false; }
    }

    private async Task<bool> CheckRedis()
    {
        try
        {
            if (redis.SingleOrDefault() is { } client)
                await client.GetDatabase().PingAsync().WaitAsync(TimeSpan.FromMilliseconds(options.Number("RedisTimeoutMs")));
            return true;
        }
        catch (Exception) { return false; }
    }
}
