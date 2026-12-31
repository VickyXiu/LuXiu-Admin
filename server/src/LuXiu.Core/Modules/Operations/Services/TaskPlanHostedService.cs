using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

/// <summary>在 Quartz 开始工作后加载全局及有效企业计划，停机前解除订阅。</summary>
public sealed class TaskPlanHostedService(TaskRegistryService registry) : IHostedService
{
    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken) => registry.Start(cancellationToken);
    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => registry.Stop(cancellationToken);
}
