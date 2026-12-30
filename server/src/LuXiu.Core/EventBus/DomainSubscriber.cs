using DotNetCore.CAP;
using DotNetCore.CAP.Messages;

namespace LuXiu.Core;

internal sealed class DomainSubscriber(Database db, IEnumerable<ISubscription> subscriptions) : ICapSubscribe
{
    [CapSubscribe(DomainMessage.Topic)]
    public Task Handle(DomainMessage message, [FromCap] CapHeader headers, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        db.SelectTenant(db.Workspace(message.TenantId));
        var store = db.Context;
        if (headers[CapStorage.DatabaseHeader] != DomainMessage.DatabaseOf(store) ||
            !long.TryParse(headers[Headers.MessageId], out var id) || id <= 0)
            throw new InvalidOperationException("Invalid CAP message scope.");
        var handler = subscriptions.Single(x => x.Name == message.EventType);
        return handler.Dispatch(store, id, message.Payload, stop);
    }
}

internal interface ISubscription
{
    string Name { get; }
    Task Dispatch(Store store, long id, string payload, CancellationToken stop);
}

internal sealed class Subscription<T>(IEnumerable<IEventHandler<T>> handlers) : ISubscription where T : IDomainEvent
{
    public string Name => typeof(T).Name;
    public Task Dispatch(Store store, long id, string payload, CancellationToken stop)
    {
        var message = JsonSerializer.Deserialize<T>(payload) ?? throw new JsonException();
        store.Atomic(() =>
        {
            if (store.Rows<EventReceipt>().Any(x => x.Id == id)) return false;
            store.Db.Insertable(new EventReceipt { Id = id, TenantId = store.Owner, HandledAt = DateTime.UtcNow }).ExecuteCommand();
            foreach (var handler in handlers) handler.Handle(store, message);
            return true;
        });
        return Task.CompletedTask;
    }
}

internal sealed class ExternalSubscription<T>(IExternalDeliveryHandler<T> handler) : ISubscription where T : IExternalDelivery
{
    public string Name => typeof(T).Name;
    public Task Dispatch(Store store, long id, string payload, CancellationToken stop) =>
        handler.Deliver(store, JsonSerializer.Deserialize<T>(payload) ?? throw new JsonException(), stop);
}
