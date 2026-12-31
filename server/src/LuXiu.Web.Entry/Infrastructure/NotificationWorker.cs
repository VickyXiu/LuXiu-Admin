/// <summary>宿主任务适配器。统一由调度器控制频率、锁与暂停状态。</summary>
public sealed class NotificationWorker(RuntimeLogSpool spool, NotificationDeliveryJob dispatcher) : IHostJobs
{
    /// <inheritdoc/>
    public void Replay(CancellationToken stop) => spool.Replay(stop, true);
    /// <inheritdoc/>
    public Task Deliver(CancellationToken stop) => dispatcher.Poll(stop);
}
