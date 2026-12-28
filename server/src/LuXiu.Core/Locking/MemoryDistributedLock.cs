using System.Collections.Concurrent;

namespace LuXiu.Core;

/// <summary>单进程开发模式使用的命名互斥锁。</summary>
public sealed class MemoryDistributedLock : IDistributedLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();
    /// <summary>非阻塞获取进程内租约。</summary>
    public ILockLease? TryAcquire(string resource)
    {
        var gate = Locks.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));
        return gate.Wait(0) ? new Lease(gate) : null;
    }

    private sealed class Lease(SemaphoreSlim gate) : ILockLease
    {
        private int disposed;
        public CancellationToken Lost => CancellationToken.None;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0) gate.Release();
        }
    }
}
