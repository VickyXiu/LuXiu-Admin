/// <summary>持有发号节点租约直至其他后台服务与请求停止，失去所有权时立即请求停机。</summary>
internal sealed class SnowIdLease(SnowIdSettings settings, IHostApplicationLifetime lifetime,
    ILogger<SnowIdLease> logger, RedisDistributedLock? redis = null) : IHostedService, IDisposable
{
    private ILockLease? lease;
    private CancellationTokenRegistration onLost;

    internal void Acquire()
    {
        // 内存模式只允许单进程，多个宿主共享 Yitter 锁保护的同一个发号器。
        if (redis == null) return;
        lease = redis.TryAcquireWorker(settings.WorkerPrefix, settings.WorkerId)
            ?? throw new InvalidOperationException($"SnowId:WorkerId {settings.WorkerId} is already leased by another instance.");
        onLost = lease.Lost.Register(() =>
        {
            logger.LogError("SnowId lease renewal failed or ownership was lost for worker {WorkerId}. Stopping host.", settings.WorkerId);
            lifetime.StopApplication();
        });
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 初始化可能耗时超过一个租约周期。租约从 Acquire 开始自动续期，监听前再次确认。
        if (redis != null && (lease == null || lease.Lost.IsCancellationRequested))
            throw new InvalidOperationException($"SnowId:WorkerId {settings.WorkerId} has no active lease.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        onLost.Dispose();
        Interlocked.Exchange(ref lease, null)?.Dispose();
    }
}
