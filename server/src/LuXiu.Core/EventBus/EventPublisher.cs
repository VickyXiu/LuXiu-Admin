using DotNetCore.CAP;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace LuXiu.Core;

internal sealed record DomainMessage(long TenantId, string EventType, string Payload)
{
    internal const string Topic = "domain";

    internal static string DatabaseOf(Store store) =>
        Equals(store.Db.CurrentConnectionConfig.ConfigId, Store.MainConfigId)
            ? "0" : store.Owner.ToString(CultureInfo.InvariantCulture);
}

internal sealed class EventPublisher(ICapPublisher publisher, IDispatcher dispatcher, ISnowflakeId ids,
    EventPump pending, IHostApplicationLifetime lifetime, ILogger<EventPublisher> logger) : IEventPublisher
{
    public void Publish<T>(Store store, T message) where T : IDomainEvent => Enqueue(store, message, null);

    public void PublishAfter<T>(Store store, T message, TimeSpan delay) where T : IExternalDelivery =>
        Enqueue(store, message, delay);

    private void Enqueue<T>(Store store, T message, TimeSpan? delay) where T : IDomainEvent
    {
        var id = ids.NextId().ToString(CultureInfo.InvariantCulture);
        var transaction = new StoreTransaction(dispatcher)
        {
            DbTransaction = store.Db.Ado.Transaction == null
                ? throw new InvalidOperationException("An active transaction is required.")
                : store.Db.CurrentConnectionConfig.DbType == DbType.Oracle ? store.Db : store.Db.Ado.Transaction
        };
        var envelope = new DomainMessage(store.Owner, typeof(T).Name, JsonSerializer.Serialize(message));
        var headers = new Dictionary<string, string?> { [Headers.MessageId] = id, [CapStorage.DatabaseHeader] = DomainMessage.DatabaseOf(store) };
        Persist(transaction, envelope, headers, delay).GetAwaiter().GetResult();
        store.AfterCommit(() =>
        {
            pending.Track(id);
            try { transaction.Commit(); }
            catch (Exception ex)
            {
                // 业务已经提交。CAP 存储仍有待发记录，由内置恢复处理器接手。
                logger.LogWarning("CAP will recover committed event {Id} ({ErrorType})", id, ex.GetType().Name);
            }
            // 仅测试夹具等待本地业务订阅。外发 HTTP 永远不阻塞业务请求。
            if (message is not IExternalDelivery) pending.WaitAsync(id, lifetime.ApplicationStopping).GetAwaiter().GetResult();
        });
    }

    private async Task Persist(StoreTransaction transaction, DomainMessage message, Dictionary<string, string?> headers, TimeSpan? delay)
    {
        var previous = publisher.Transaction;
        publisher.Transaction = transaction;
        try
        {
            if (delay is { } after)
                await publisher.PublishDelayAsync(after, DomainMessage.Topic, message, headers).ConfigureAwait(false);
            else
                await publisher.PublishAsync(DomainMessage.Topic, message, headers).ConfigureAwait(false);
        }
        finally { publisher.Transaction = previous; }
    }

    // Store.Atomic 是物理事务的唯一所有者。回滚会丢弃 AfterCommit 和 CAP 的未发送缓冲。
    private sealed class StoreTransaction(IDispatcher dispatcher) : CapTransactionBase(dispatcher)
    {
        public override void Commit() { DbTransaction = null; Flush(); }
        public override Task CommitAsync(CancellationToken cancellationToken = default) { DbTransaction = null; return FlushAsync(); }
        public override void Rollback() => DbTransaction = null;
        public override Task RollbackAsync(CancellationToken cancellationToken = default) { Rollback(); return Task.CompletedTask; }
        public override void Dispose() => DbTransaction = null;
    }
}
