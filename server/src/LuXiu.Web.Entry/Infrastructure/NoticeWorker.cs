/// <summary>定时轮询后台任务的托管服务。</summary>
public sealed class NoticeWorker(IServiceScopeFactory scopes, ILogger<NoticeWorker> logger, IConfiguration cfg) : BackgroundService
{
    /// <summary>按配置周期在独立服务作用域内检查到期任务，收到停止信号后退出。</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = Math.Min(1000, cfg.Number("Notice:TickMs"));
        var archiveCheck = TimeSpan.FromMilliseconds(cfg.Number("LogArchive:CheckIntervalMs"));
        var nextArchiveCheck = DateTime.MinValue;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(interval));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var check = DateTime.UtcNow >= nextArchiveCheck;
                scope.ServiceProvider.GetRequiredService<Operations>().Poll(stoppingToken, check);
                if (check) nextArchiveCheck = DateTime.UtcNow + archiveCheck;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Could not poll scheduled tasks: {Type}", ex.GetType().Name);
            }
        }
    }
}
