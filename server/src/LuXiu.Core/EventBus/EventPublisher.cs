using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

internal sealed class EventPublisher(IEventQueue queue, EventPump pump, IHostEnvironment environment,
    ILogger<EventPublisher> logger) : IEventPublisher
{
    public void Publish<T>(Store store, T message) where T : IDomainEvent
    {
        var row = new OutboxMessage
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = store.Owner, CreatedAt = DateTime.UtcNow,
            EventType = typeof(T).Name, Payload = JsonSerializer.Serialize(message)
        };
        store.AfterCommit(() =>
        {
            try { queue.Push(new(row.TenantId, row.Id)); }
            catch (Exception ex)
            {
                logger.LogWarning("Queued event {Id} deferred to outbox recovery ({Type})", row.Id, ex.GetType().Name);
            }
            if (environment.IsEnvironment("Testing")) Task.Run(() => pump.DrainAsync()).GetAwaiter().GetResult();
        });
        store.Db.Insertable(row).ExecuteCommand();
    }
}

internal interface ISubscription
{
    string Name { get; }
    void Dispatch(Store store, string payload);
}

internal sealed class Subscription<T>(IEnumerable<IEventHandler<T>> handlers) : ISubscription where T : IDomainEvent
{
    public string Name => typeof(T).Name;
    public void Dispatch(Store store, string payload)
    {
        var message = JsonSerializer.Deserialize<T>(payload) ?? throw new JsonException();
        foreach (var handler in handlers) handler.Handle(store, message);
    }
}
