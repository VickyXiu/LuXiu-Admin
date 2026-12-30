using System.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>由 HealthChecks 分别建立探测作用域并控制各自的超时时间。</summary>
public sealed class DatabaseCheck(Database database) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        var db = database.Main.Db;
        var connection = (System.Data.Common.DbConnection)db.Ado.Connection;
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = db.CurrentConnectionConfig.DbType == DbType.Oracle ? "SELECT 1 FROM dual" : "SELECT 1";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1
            ? HealthCheckResult.Healthy() : HealthCheckResult.Degraded();
    }
}

/// <summary>仅在启用共享缓存时检查当前节点到 Redis 的连通性。</summary>
public sealed class RedisCheck(IEnumerable<IConnectionMultiplexer> connections) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        if (connections.SingleOrDefault() is { } client)
            await client.GetDatabase().PingAsync().WaitAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}

/// <summary>探测结果必须是本节点的。并发探测由 HybridCache 合并，Redis 故障不影响结果读取。</summary>
public sealed class HealthProbe(HealthCheckService checks, HybridCache cache, IConfiguration cfg)
{
    private readonly int duration = cfg.Number("Operations:Health:ResultCacheMs", 0);
    private static readonly DateTime Started = ProcessStart();

    private static DateTime ProcessStart()
    {
        using var process = Process.GetCurrentProcess();
        return process.StartTime.ToUniversalTime();
    }

    /// <summary>仅返回可用性，不向匿名请求暴露连接或故障详情。</summary>
    public Task<HealthReport> Check(CancellationToken cancellation = default) => duration == 0
        ? Probe(cancellation).AsTask()
        : cache.GetOrCreateAsync<HealthReport>("health:local", Probe, new HybridCacheEntryOptions
        {
            Flags = HybridCacheEntryFlags.DisableDistributedCache,
            Expiration = TimeSpan.FromMilliseconds(duration),
            LocalCacheExpiration = TimeSpan.FromMilliseconds(duration)
        }, cancellationToken: cancellation).AsTask();

    private async ValueTask<HealthReport> Probe(CancellationToken cancellation)
    {
        var result = await checks.CheckHealthAsync(cancellation);
        var now = DateTime.UtcNow;
        var database = result.Entries["database"].Status == HealthStatus.Healthy;
        var redis = result.Entries["redis"].Status == HealthStatus.Healthy;
        return new(database && redis ? "Healthy" : "Degraded", database, redis, (now - Started).TotalSeconds, now);
    }
}
