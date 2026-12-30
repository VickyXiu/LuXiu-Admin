using System.Collections.Concurrent;

namespace LuXiu.Core;

/// <summary>单进程开发模式使用的命名互斥锁。</summary>
public sealed class MemoryDistributedLock(IConfiguration configuration) : IDistributedLock
{
    // 与 Redis 使用相同的隔离边界。仅保留持有中的租约，避免按企业累积已释放的锁。
    private static readonly ConcurrentDictionary<(string Namespace, string Resource), byte> Locks = new();
    private readonly string scope = configuration.RequiredText("Redis:Namespace");

    /// <summary>非阻塞获取进程内租约。</summary>
    public ILockLease? TryAcquire(string resource)
    {
        var key = (scope, resource);
        return Locks.TryAdd(key, 0) ? new Lease(key) : null;
    }

    private sealed class Lease((string Namespace, string Resource) key) : ILockLease
    {
        private int disposed;
        public CancellationToken Lost => CancellationToken.None;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0) Locks.TryRemove(key, out _);
        }
    }
}
