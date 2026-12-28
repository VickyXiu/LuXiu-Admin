using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>处理已提交的事件，并定期补投因中断或队列故障而未确认的记录。</summary>
public sealed class EventPump : BackgroundService
{
    private readonly IServiceScopeFactory scopes;
    private readonly RetryEventHandlerExecutor executor;
    private readonly IEventQueue queue;
    private readonly ILogger<EventPump> logger;
    private readonly SemaphoreSlim consumer = new(1, 1);

    internal EventPump(IServiceScopeFactory scopes, RetryEventHandlerExecutor executor, IEventQueue queue, ILogger<EventPump> logger)
    {
        this.scopes = scopes;
        this.executor = executor;
        this.queue = queue;
        this.logger = logger;
    }

    private void Process(EventPointer pointer, int failures = 0)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        db.SelectTenant(db.Main.Get<Tenant>(pointer.TenantId));
        var store = db.Context;
        var row = store.Rows<OutboxMessage>().First(x => x.Id == pointer.Id && x.TenantId == pointer.TenantId && !x.Dead);
        if (row == null) return;
        if (failures > 0)
        {
            store.Db.Updateable<OutboxMessage>().SetColumns(x => new OutboxMessage { Dead = true, Attempts = failures })
                .Where(x => x.Id == pointer.Id && x.TenantId == pointer.TenantId).ExecuteCommand();
            return;
        }

        store.Atomic(() =>
        {
            // 删除和处理同事务，其他节点的重复唤醒无法再次认领，失败回滚后还可重试。
            if (store.Db.Deleteable<OutboxMessage>().Where(x => x.Id == pointer.Id && x.TenantId == pointer.TenantId && !x.Dead)
                    .ExecuteCommand() == 0) return false;
            scope.ServiceProvider.GetServices<ISubscription>().Single(s => s.Name == row.EventType)
                .Dispatch(store, row.Payload);
            return true;
        });
    }

    private Task Dispatch(EventPointer pointer, CancellationToken token) =>
        executor.ExecuteAsync(pointer.Id, () => Process(pointer), n => Process(pointer, n), token);

    private async Task Recover(CancellationToken token)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenants = db.Main.Rows<Tenant>().Where(t => t.Id != Store.Platform && t.Status == 1).ToList();
        foreach (var tenant in tenants.Prepend(null))
        {
            try
            {
                var store = tenant == null ? db.Main : db.For(tenant);
                var rows = store.Rows<OutboxMessage>().Where(x => !x.Dead).OrderBy(x => x.Id)
                    .Select(x => new { x.TenantId, x.Id }).Take(100).ToList();
                foreach (var row in rows) await Dispatch(new(row.TenantId, row.Id), token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError("Outbox recovery failed for tenant {Tenant} ({Type})", tenant?.Id, ex.GetType().Name);
            }
        }
    }

    /// <summary>等待当前队列排空，并处理尚未入队的已提交记录。供集成测试使用。</summary>
    public async Task DrainAsync(CancellationToken token = default)
    {
        await consumer.WaitAsync(token);
        try
        {
            while (queue.Pop() is { } pointer) await Dispatch(pointer, token);
            await Recover(token);
        }
        finally { consumer.Release(); }
    }

    /// <summary>持续消费通知指针，队列不可用时仍按数据库发件箱恢复。</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextRecovery = DateTime.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (DateTime.UtcNow >= nextRecovery)
                {
                    nextRecovery = DateTime.UtcNow.AddSeconds(30);
                    await Recover(stoppingToken);
                }
                if (queue.Pop() is { } pointer) await Dispatch(pointer, stoppingToken);
                else await Task.Delay(200, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Event consumer deferred ({Type})", ex.GetType().Name);
                await Task.Delay(1000, stoppingToken);
            }
        }
    }
}
