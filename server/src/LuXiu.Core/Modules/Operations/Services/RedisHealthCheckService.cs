using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>仅在启用共享缓存时检查当前节点到 Redis 的连通性。</summary>
public sealed class RedisHealthCheckService(IEnumerable<IConnectionMultiplexer> connections) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        if (connections.SingleOrDefault() is { } client)
            await client.GetDatabase().PingAsync().WaitAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
