using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task RecoveryReplaysCommittedCacheInvalidationOnlyOnceWithoutQueueSignal()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<Database>().Main;
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var before = revision.Revision;
        store.Db.Insertable(new OutboxMessage {
            TenantId = Store.Platform,
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), CreatedAt = DateTime.UtcNow,
            EventType = "CacheInvalidated", Payload = "{}"
        }).ExecuteCommand();
        var pump = services.GetRequiredService<EventPump>();
        await pump.DrainAsync();
        await pump.DrainAsync();
        Assert.Equal(before + 1, revision.Revision);
    }

    private sealed record Unregistered : IDomainEvent;

    [Fact]
    public async Task RollbackDoesNotEnqueueAndUnknownEventsBecomeDeadLetters()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<Database>().Main;
        var publisher = services.GetRequiredService<IEventPublisher>();
        var pump = services.GetRequiredService<EventPump>();
        Assert.Throws<InvalidOperationException>(() => store.Atomic<bool>(() =>
        {
            publisher.Publish(store, new Unregistered());
            throw new InvalidOperationException();
        }));
        await pump.DrainAsync();
        Assert.False(store.Rows<OutboxMessage>().Any(x => x.EventType == nameof(Unregistered)));
        store.Atomic(() =>
        {
            publisher.Publish(store, new Unregistered());
            return true;
        });
        await pump.DrainAsync();
        var dead = Assert.Single(store.Rows<OutboxMessage>().Where(x => x.EventType == nameof(Unregistered)).ToList());
        Assert.True(dead.Dead);
        Assert.Equal(4, dead.Attempts);
    }

    [Fact]
    public async Task TransientEventFailuresAreRetriedAndProcessingStopsAfterSuccess()
    {
        var executor = new RetryEventHandlerExecutor(NullLogger<RetryEventHandlerExecutor>.Instance, TimeProvider.System);
        int attempts = 0;
        await executor.ExecuteAsync(1, () =>
        {
            if (++attempts < 3) throw new InvalidOperationException();
        }, _ => Assert.Fail("Unexpected dead letter"), default);
        Assert.Equal(3, attempts);
    }
}
