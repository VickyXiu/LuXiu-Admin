using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

/// <summary>隔离测试的投递屏障。只跟踪已提交的测试消息，CAP 落库确认后唤醒等待者，不启动后台线程。</summary>
public sealed class EventPump(IHostEnvironment environment)
{
    // 内存 Broker 可以先完成订阅再更新发布记录。两个方向都落库后才能放行断言或关闭夹具。
    private sealed class Acknowledgements
    {
        internal readonly TaskCompletionSource Published = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Consumed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly ConcurrentDictionary<string, Acknowledgements>? pending =
        environment.IsEnvironment("Testing") ? new() : null;

    internal void Track(string id) => pending?.TryAdd(id, new());

    internal void Acknowledge(string id, bool published, bool failed = false)
    {
        if (pending == null || !pending.TryGetValue(id, out var signal)) return;
        if (published) signal.Published.TrySetResult();
        if (!published || failed) signal.Consumed.TrySetResult();
        if (signal.Published.Task.IsCompleted && signal.Consumed.Task.IsCompleted) pending.TryRemove(new(id, signal));
    }

    internal async Task WaitAsync(string id, CancellationToken token)
    {
        if (pending == null || !pending.TryGetValue(id, out var signal)) return;
        try
        {
            await Task.WhenAll(signal.Published.Task, signal.Consumed.Task)
                .WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
        }
        finally { pending.TryRemove(new(id, signal)); }
    }

    /// <summary>等待当前夹具已提交的消息完成消费或达到 CAP 失败阈值。</summary>
    public async Task DrainAsync(CancellationToken token = default)
    {
        // 处理原消息时可能在同一事务中登记下一次延迟投递。
        while (pending is { IsEmpty: false })
            await Task.WhenAll(pending.Keys.Select(id => WaitAsync(id, token))).ConfigureAwait(false);
    }
}
