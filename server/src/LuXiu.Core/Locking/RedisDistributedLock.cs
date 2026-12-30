using Medallion.Threading;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using RedisLock = Medallion.Threading.Redis.RedisDistributedLock;

namespace LuXiu.Core;

/// <summary>使用 Medallion 的 Redis 租约。持有者续期、失锁检测和按令牌释放均由库负责。</summary>
public sealed class RedisDistributedLock(IConnectionMultiplexer connection, IConfiguration config,
    ILogger<RedisDistributedLock> logger) : IDistributedLock
{
    private readonly string prefix = config.RequiredText("Redis:Namespace") + ":";

    /// <inheritdoc/>
    public ILockLease? TryAcquire(string resource) => Acquire(prefix + "lock:" + resource);

    /// <summary>独立的发号节点键。仅在前任释放或租约到期后才允许新进程持有。</summary>
    public ILockLease? TryAcquireWorker(string workerPrefix, int workerId) =>
        Acquire($"{prefix}{workerPrefix}:worker:{workerId}");

    private ILockLease? Acquire(string key)
    {
        try
        {
            var mutex = new RedisLock(key, connection.GetDatabase(), options =>
                options.Expiry(TimeSpan.FromMinutes(1)).ExtensionCadence(TimeSpan.FromSeconds(20)));
            return mutex.TryAcquire() is { } handle ? new Lease(handle, logger) : null;
        }
        catch (Exception e) when (e is RedisException or TimeoutException)
        {
            throw new Fault(ErrorCodes.TaskLockUnavailable);
        }
    }

    private sealed class Lease(IDistributedSynchronizationHandle handle, ILogger logger) : ILockLease
    {
        public CancellationToken Lost { get; } = handle.HandleLostToken;

        public void Dispose()
        {
            try { handle.Dispose(); }
            catch (Exception e) when (e is RedisException or TimeoutException)
            {
                logger.LogWarning("Could not release the Redis lease. It will expire automatically.");
            }
        }
    }
}
