using DotNetCore.CAP;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Persistence;
using DotNetCore.CAP.Serialization;
using Microsoft.Extensions.Options;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private static Host RecoveryHost() => new()
    {
        TestServices = services => services.PostConfigure<CapOptions>(options =>
        {
            options.FailedRetryInterval = 1;
            options.FallbackWindowLookbackSeconds = 2;
        })
    };

    private static string MessageTable(Store store, bool sent) =>
        store.Db.CurrentConnectionConfig.DbType == SqlSugar.DbType.Sqlite
            ? sent ? "`cap.Published`" : "`cap.Received`"
            : sent ? "`cap.published`" : "`cap.received`";

    [Fact]
    public async Task RecoveryReplaysCommittedCacheInvalidationOnlyOnceWithoutQueueSignal()
    {
        using var isolated = RecoveryHost();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<Database>().Main;
        var revision = services.GetRequiredService<IDictionaryRevision>();
        var before = revision.Revision;
        var publisher = services.GetRequiredService<IEventPublisher>();
        store.Atomic(() => { publisher.Publish(store, new CacheInvalidated()); return true; });
        var id = store.Rows<EventReceipt>().Single().Id;
        Assert.Equal(before + 1, revision.Revision);
        // 还原“提交后进程退出，Broker 尚未确认”的持久状态。CAP 恢复后同一消息不得再次执行业务。
        var sent = MessageTable(store, true);
        var received = MessageTable(store, false);
        var pump = services.GetRequiredService<EventPump>();
        pump.Track(id.ToString());
        store.Db.Ado.ExecuteCommand($"UPDATE {sent} SET StatusName='Scheduled', ExpiresAt=NULL WHERE Id={id}");
        await pump.DrainAsync();
        Assert.Equal(2, store.Db.Ado.GetInt($"SELECT COUNT(*) FROM {received} WHERE StatusName='Succeeded'"));
        Assert.Single(store.Rows<EventReceipt>().ToList());
        Assert.Equal(before + 1, revision.Revision);
        Assert.Equal("Succeeded", store.Db.Ado.GetString($"SELECT StatusName FROM {sent} WHERE Id={id}"));
    }

    // 没有外部 Oracle 依赖时，用独立 SQLite 数据文件实测同一份 SqlSugar 适配器的 CAP 存储契约。
    [Fact]
    public async Task CapRelationalAdapterPersistsAtomicMessagesAndAuditsUsingSqlSugar()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var config = new SqlSugar.ConnectionConfig
        {
            DbType = SqlSugar.DbType.Sqlite, InitKeyType = SqlSugar.InitKeyType.Attribute, IsAutoCloseConnection = true,
            ConnectionString = $"Data Source={Path.Combine(host.Root, "cap-adapter.db")};Pooling=False"
        };
        var ids = services.GetRequiredService<ISnowflakeId>();
        using var storage = new OracleCapStorage(config, services.GetRequiredService<IOptions<CapOptions>>().Value,
            ids, services.GetRequiredService<ISerializer>(), services.GetRequiredService<IDistributedLock>());
        await storage.InitializeAsync(default);
        using var store = new Store(config, Store.System);
        var id = ids.NextId();
        var message = new Message(new Dictionary<string, string?>
        {
            [Headers.MessageId] = id.ToString(), [Headers.MessageName] = DomainMessage.Topic
        }, new DomainMessage(Store.System, nameof(CacheInvalidated), "{}"));
        MediumMessage Publish() => storage.StoreMessageAsync(DomainMessage.Topic, message, store.Db).GetAwaiter().GetResult();
        Assert.Throws<InvalidOperationException>(() => store.Atomic<bool>(() =>
        {
            Publish();
            throw new InvalidOperationException("rollback");
        }));
        Assert.Null(await storage.GetPublishedMessageAsync(id));
        var sent = store.Atomic(Publish);
        Assert.Equal(id.ToString(), (await storage.GetPublishedMessageAsync(id))!.DbId);
        var pending = await storage.GetPublishedMessagesOfNeedRetry(TimeSpan.FromSeconds(-1));
        Assert.Equal(id.ToString(), Assert.Single(pending).DbId);
        sent.ExpiresAt = DateTime.Now.AddMinutes(-1);
        await storage.ChangePublishStateAsync(sent, StatusName.Succeeded);
        var received = await storage.StoreReceivedMessageAsync(DomainMessage.Topic, "domain", message);
        await storage.ChangeReceiveStateAsync(received, StatusName.Succeeded);
        await storage.StoreReceivedExceptionMessageAsync(DomainMessage.Topic, "domain", received.Content);
        var counts = await storage.GetStatisticsAsync();
        Assert.Equal((1, 1, 1), (counts.PublishedSucceeded, counts.ReceivedSucceeded, counts.ReceivedFailed));
        Assert.Equal(1, await storage.DeleteExpiresAsync(storage.GetPublishedTableName(), DateTime.Now));
        Assert.Null(await storage.GetPublishedMessageAsync(id));
        Assert.True(await storage.AcquireLockAsync("publish", TimeSpan.FromMinutes(1), "one"));
        Assert.False(await storage.AcquireLockAsync("publish", TimeSpan.FromMinutes(1), "two"));
        await storage.ReleaseLockAsync("publish", "one");
        Assert.True(await storage.AcquireLockAsync("publish", TimeSpan.FromMinutes(1), "two"));
    }

    private sealed record Unregistered : IDomainEvent;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RollbackDoesNotEnqueueAndUnknownEventsBecomeDeadLetters(int kind)
    {
        using var isolated = RecoveryHost();
        var system = new ApiTests(isolated);
        using var http = system.api;
        await system.Login();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var (client, store) = await OpenCompany(isolated, system, db, kind);
        using var company = client.api;
        var publisher = services.GetRequiredService<IEventPublisher>();
        var pump = services.GetRequiredService<EventPump>();
        var sent = MessageTable(store, true);
        var received = MessageTable(store, false);
        Assert.Throws<InvalidOperationException>(() => store.Atomic<bool>(() =>
        {
            publisher.Publish(store, new Unregistered());
            Assert.Equal(1, store.Db.Ado.GetInt($"SELECT COUNT(*) FROM {sent}"));
            throw new InvalidOperationException("rollback");
        }));
        await pump.DrainAsync();
        Assert.Equal(0, store.Db.Ado.GetInt($"SELECT COUNT(*) FROM {sent}"));
        Assert.Equal(0, store.Db.Ado.GetInt($"SELECT COUNT(*) FROM {received}"));
        store.Atomic(() => { publisher.Publish(store, new Unregistered()); return true; });
        await pump.DrainAsync();
        Assert.Equal(4, store.Db.Ado.GetInt($"SELECT Retries FROM {received} WHERE StatusName='Failed'"));
        Assert.Equal("Succeeded", store.Db.Ado.GetString($"SELECT StatusName FROM {sent}"));
        Assert.Empty(store.Rows<EventReceipt>().ToList());
        if (kind == 2) Assert.Equal(0, db.Main.Db.Ado.GetInt($"SELECT COUNT(*) FROM {sent}"));
    }

    private sealed record RetryProbe : IDomainEvent;
    private sealed class FlakyHandler : IEventHandler<RetryProbe>
    {
        public int Attempts;
        public void Handle(Store store, RetryProbe message)
        {
            if (Interlocked.Increment(ref Attempts) < 3) throw new InvalidOperationException("Transient");
        }
    }

    [Fact]
    public async Task TransientEventFailuresAreRetriedAndProcessingStopsAfterSuccess()
    {
        var handler = new FlakyHandler();
        using var isolated = new Host
        {
            TestServices = services =>
            {
                services.AddSingleton<IEventHandler<RetryProbe>>(handler);
                services.AddScoped<ISubscription, Subscription<RetryProbe>>();
            }
        };
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<Database>().Main;
        store.Atomic(() => { services.GetRequiredService<IEventPublisher>().Publish(store, new RetryProbe()); return true; });
        await services.GetRequiredService<EventPump>().DrainAsync();
        Assert.Equal(3, handler.Attempts);
        Assert.Single(store.Rows<EventReceipt>().ToList());
        var storage = services.GetRequiredService<IDataStorage>();
        Assert.Empty(await storage.GetReceivedMessagesOfNeedRetry(TimeSpan.Zero));
        Assert.Equal(2, store.Db.Ado.GetInt($"SELECT Retries FROM {MessageTable(store, false)} WHERE StatusName='Succeeded'"));
        if (services.GetService<StackExchange.Redis.IConnectionMultiplexer>() is { } redis)
        {
            var broker = redis.GetDatabase();
            var groups = await broker.StreamGroupInfoAsync(isolated.RedisNamespace + ":cap.domain");
            Assert.Equal(0, Assert.Single(groups).PendingMessageCount);
            var stream = isolated.RedisNamespace + ":receipt-check";
            var first = await broker.StreamAddAsync(stream, "item", "first", "1-0");
            var second = await broker.StreamAddAsync(stream, "item", "second", "2-0");
            await broker.StreamCreateConsumerGroupAsync(stream, "readers", "0-0");
            Assert.Equal(2, (await broker.StreamReadGroupAsync(stream, "readers", "consumer", ">", 2)).Length);
            Assert.Equal(1, await broker.StreamAcknowledgeAsync(stream, "readers", first));
            await CapStorage.TrimAcknowledged(redis, stream, DateTimeOffset.UtcNow);
            var retained = await broker.StreamRangeAsync(stream);
            Assert.Equal(second, retained.Last().Id);
            if (redis.GetServer((await broker.IdentifyEndpointAsync(stream))!).Version >= new Version(8, 2))
                Assert.Single(retained);
            else Assert.Equal(2, retained.Length);
        }

        var old = new EventReceipt { Id = services.GetRequiredService<ISnowflakeId>().NextId(),
            TenantId = store.Owner, HandledAt = DateTime.UtcNow.AddYears(-1) };
        store.Db.Insertable(old).ExecuteCommand();
        var tables = services.GetRequiredService<IStorageInitializer>();
        var received = tables.GetReceivedTableName();
        Assert.Equal(0, await storage.DeleteExpiresAsync(received, DateTime.Now, token: new CancellationToken(true)));
        Assert.Equal(2, store.Rows<EventReceipt>().Count());
        await storage.DeleteExpiresAsync(received, DateTime.Now);
        Assert.NotEqual(old.Id, Assert.Single(store.Rows<EventReceipt>().ToList()).Id);
    }
}
