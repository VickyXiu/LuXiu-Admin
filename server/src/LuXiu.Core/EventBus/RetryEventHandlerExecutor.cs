using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>短暂处理失败时按指数退避重试，达到上限后登记死信。</summary>
public sealed class RetryEventHandlerExecutor(ILogger<RetryEventHandlerExecutor> logger, TimeProvider clock)
{
    /// <summary>每次尝试使用新的处理作用域，停止信号不会计作业务失败。</summary>
    public async Task ExecuteAsync(long id, Action process, Action<int> deadLetter, CancellationToken token)
    {
        const int attempts = 4;
        for (int n = 1; n <= attempts; n++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                process();
                return;
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                if (n == attempts)
                {
                    deadLetter(n);
                    logger.LogError("Event {Id} dead-lettered after {Count} attempts ({Type})", id, n, ex.GetType().Name);
                    return;
                }
                logger.LogWarning("Event {Id} attempt {Count} failed ({Type})", id, n, ex.GetType().Name);
                await Task.Delay(TimeSpan.FromMilliseconds(100 << (n - 1)), clock, token);
            }
        }
    }
}
