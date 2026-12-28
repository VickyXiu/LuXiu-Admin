namespace LuXiu.Core;

/// <summary>同一资源在不同节点间互斥执行。</summary>
public interface IDistributedLock
{
    /// <summary>立即尝试获取租约，资源被占用时返回空。</summary>
    ILockLease? TryAcquire(string resource);
}

/// <summary>持有期间自动续期的锁，释放时只删除自身租约。</summary>
public interface ILockLease : IDisposable
{
    /// <summary>续期失败时通知处理器停止后续工作。</summary>
    CancellationToken Lost { get; }
}
