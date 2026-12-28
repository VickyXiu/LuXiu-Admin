/// <summary>异步投递流程回调，不占用调度器的公告与心跳轮询线程。</summary>
public sealed class ApprovalDeliveryWorker(IServiceScopeFactory scopes, ILogger<ApprovalDeliveryWorker> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var tick = new PeriodicTimer(TimeSpan.FromSeconds(3));
        while (await tick.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OaDispatcher>().Poll(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Approval delivery worker interrupted ({Type})", error.GetType().Name);
            }
        }
    }
}
