using System.Threading.RateLimiting;

namespace LuXiu.Core;

/// <summary>同一进程内按命名空间和资源独占，空闲分区由标准限流器回收。</summary>
public sealed class MemoryDistributedLock(IConfiguration configuration) : IDistributedLock
{
    private static readonly PartitionedRateLimiter<string> Locks = PartitionedRateLimiter.Create<string, string>(
        key => RateLimitPartition.GetConcurrencyLimiter(key, _ => new() { PermitLimit = 1, QueueLimit = 0 }));
    private readonly string scope = configuration.RequiredText("Redis:Namespace");

    /// <inheritdoc/>
    public ILockLease? TryAcquire(string resource)
    {
        var lease = Locks.AttemptAcquire($"{scope}:lock:{resource}");
        if (lease.IsAcquired) return new Lease(lease);
        lease.Dispose();
        return null;
    }

    private sealed class Lease(RateLimitLease lease) : ILockLease
    {
        public CancellationToken Lost => CancellationToken.None;
        public void Dispose() => lease.Dispose();
    }
}
