using DotNetCore.CAP;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Monitoring;
using DotNetCore.CAP.Persistence;
using DotNetCore.CAP.Serialization;

namespace LuXiu.Core;

// CAP 10 未提供 Oracle 存储。这里只适配现有 SqlSugar 驱动的持久化操作，传输、确认、补偿和重试均交给 CAP。
// 两个模型只用于 Oracle 适配器，由 CAP 初始化器建表，不参与其他数据库的业务实体扫描。
internal sealed partial class OracleCapStorage(ConnectionConfig config, CapOptions options, ISnowflakeId ids,
    ISerializer serializer, IDistributedLock locks) : IDataStorage, IStorageInitializer, IMonitoringApi, IDisposable
{
    private class Entry
    {
        [SugarColumn(IsPrimaryKey = true)] public long Id { get; set; }
        [SugarColumn(Length = 20)] public string MsgVersion { get; set; } = "";
        [SugarColumn(Length = 256)] public string Topic { get; set; } = "";
        [SugarColumn(Length = 256, IsNullable = true)] public string? ConsumerGroup { get; set; }
        [SugarColumn(ColumnDataType = "clob")] public string Content { get; set; } = "";
        public int Retries { get; set; }
        public DateTime Added { get; set; }
        [SugarColumn(IsNullable = true)] public DateTime? ExpiresAt { get; set; }
        [SugarColumn(Length = 24)] public string StatusName { get; set; } = "";
    }

    [SugarIndex("IX_CAP_PUB_STATE", nameof(Entry.StatusName), OrderByType.Asc, nameof(Entry.Added), OrderByType.Asc)]
    private sealed class CapPublished : Entry;
    [SugarIndex("IX_CAP_REC_STATE", nameof(Entry.StatusName), OrderByType.Asc, nameof(Entry.Added), OrderByType.Asc)]
    private sealed class CapReceived : Entry;

    public string GetPublishedTableName() => nameof(CapPublished);
    public string GetReceivedTableName() => nameof(CapReceived);
    public string GetLockTableName() => "cap:retry";

    private SqlSugarClient Open() => new(new ConnectionConfig
    {
        ConnectionString = config.ConnectionString, DbType = config.DbType,
        InitKeyType = InitKeyType.Attribute, IsAutoCloseConnection = true
    });

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var db = Open();
        db.CodeFirst.InitTables<CapPublished, CapReceived>();
        return Task.CompletedTask;
    }

    private async Task<T> Use<T>(object? transaction, Func<ISqlSugarClient, Task<T>> work)
    {
        if (transaction is ISqlSugarClient client) return await work(client).ConfigureAwait(false);
        if (transaction != null) throw new InvalidOperationException("Expected the active SqlSugar transaction.");
        using var db = Open();
        return await work(db).ConfigureAwait(false);
    }

    private MediumMessage Read(Entry row) => new()
    {
        DbId = row.Id.ToString(), Content = row.Content, Origin = serializer.Deserialize(row.Content) ?? throw new JsonException(),
        Retries = row.Retries, Added = row.Added, ExpiresAt = row.ExpiresAt
    };

    private async Task<MediumMessage> Insert<T>(string name, string? group, Message message, object? transaction)
        where T : Entry, new()
    {
        var row = new T
        {
            Id = group == null ? long.Parse(message.GetId()) : ids.NextId(), Topic = name, ConsumerGroup = group,
            Content = serializer.Serialize(message), Added = DateTime.Now, MsgVersion = options.Version, StatusName = nameof(StatusName.Scheduled)
        };
        await Use(transaction, db => db.Insertable(row).ExecuteCommandAsync()).ConfigureAwait(false);
        return new() { DbId = row.Id.ToString(), Origin = message, Content = row.Content, Added = row.Added };
    }

    public Task<MediumMessage> StoreMessageAsync(string name, Message content, object? transaction = null) =>
        Insert<CapPublished>(name, null, content, transaction);

    public Task<MediumMessage> StoreReceivedMessageAsync(string name, string group, Message content) =>
        Insert<CapReceived>(name, group, content, null);

    public Task StoreReceivedExceptionMessageAsync(string name, string group, string content) =>
        Use(null, db => db.Insertable(new CapReceived
        {
            Id = ids.NextId(), Topic = name, ConsumerGroup = group, Content = content, MsgVersion = options.Version,
            Added = DateTime.Now, Retries = options.FailedRetryCount, StatusName = nameof(StatusName.Failed),
            ExpiresAt = DateTime.Now.AddSeconds(options.FailedMessageExpiredAfter)
        }).ExecuteCommandAsync());

    private Task Change<T>(MediumMessage message, StatusName state, object? transaction) where T : Entry, new() =>
        Use(transaction, db => db.Updateable(new T
        {
            Id = long.Parse(message.DbId), Content = serializer.Serialize(message.Origin), Retries = message.Retries,
            StatusName = state.ToString(), ExpiresAt = message.ExpiresAt
        }).UpdateColumns(x => new { x.Content, x.Retries, x.StatusName, x.ExpiresAt }).ExecuteCommandAsync());

    public Task ChangePublishStateAsync(MediumMessage message, StatusName state, object? transaction = null) =>
        Change<CapPublished>(message, state, transaction);
    public Task ChangeReceiveStateAsync(MediumMessage message, StatusName state) => Change<CapReceived>(message, state, null);

    private async Task<IEnumerable<MediumMessage>> Pending<T>(TimeSpan age) where T : Entry, new()
    {
        var before = DateTime.Now - age;
        using var db = Open();
        var rows = await db.Queryable<T>().Where(x => x.MsgVersion == options.Version && x.Added < before &&
            x.Retries < options.FailedRetryCount && (x.StatusName == nameof(StatusName.Failed) || x.StatusName == nameof(StatusName.Scheduled)))
            .OrderBy(x => x.Id).Take(200).ToListAsync().ConfigureAwait(false);
        return rows.Select(Read).ToArray();
    }

    public Task<IEnumerable<MediumMessage>> GetPublishedMessagesOfNeedRetry(TimeSpan lookbackSeconds) => Pending<CapPublished>(lookbackSeconds);
    public Task<IEnumerable<MediumMessage>> GetReceivedMessagesOfNeedRetry(TimeSpan lookbackSeconds) => Pending<CapReceived>(lookbackSeconds);

    public Task ChangePublishStateToDelayedAsync(string[] ids)
    {
        var keys = ids.Select(long.Parse).ToArray();
        return Use(null, db => db.Updateable<CapPublished>().SetColumns(x => x.StatusName == nameof(StatusName.Delayed))
            .Where(x => keys.Contains(x.Id)).ExecuteCommandAsync());
    }

    public async Task ScheduleMessagesOfDelayedAsync(Func<object, IEnumerable<MediumMessage>, Task> scheduleTask, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var soon = DateTime.Now.AddMinutes(2);
        var missed = DateTime.Now.AddMinutes(-1);
        using var db = Open();
        await db.Ado.BeginTranAsync().ConfigureAwait(false);
        try
        {
            var rows = await db.Queryable<CapPublished>().Where(x => x.MsgVersion == options.Version &&
                (x.StatusName == nameof(StatusName.Delayed) && x.ExpiresAt < soon ||
                 x.StatusName == nameof(StatusName.Queued) && x.ExpiresAt < missed))
                .OrderBy(x => x.ExpiresAt).Take(options.SchedulerBatchSize).ToListAsync(token).ConfigureAwait(false);
            if (rows.Count > 0) await scheduleTask(db, rows.Select(Read)).ConfigureAwait(false);
            await db.Ado.CommitTranAsync().ConfigureAwait(false);
        }
        catch
        {
            await db.Ado.RollbackTranAsync().ConfigureAwait(false);
            throw;
        }
    }

    public Task<int> DeleteReceivedMessageAsync(long id) => Use(null, db => db.Deleteable<CapReceived>().In(id).ExecuteCommandAsync());
    public Task<int> DeletePublishedMessageAsync(long id) => Use(null, db => db.Deleteable<CapPublished>().In(id).ExecuteCommandAsync());

    public Task<int> DeleteExpiresAsync(string table, DateTime timeout, int batchCount = 1000, CancellationToken token = default) =>
        Use(null, async db =>
        {
            var keys = await db.Queryable<Entry>().AS(table).Where(x => x.ExpiresAt < timeout &&
                (x.StatusName == nameof(StatusName.Failed) || x.StatusName == nameof(StatusName.Succeeded)))
                .OrderBy(x => x.Id).Take(batchCount).Select(x => x.Id).ToListAsync(token).ConfigureAwait(false);
            return keys.Count == 0 ? 0 : await db.Deleteable<Entry>().AS(table).In(keys).ExecuteCommandAsync(token).ConfigureAwait(false);
        });

    // 可选的 CAP 补偿互斥沿用系统自动续租的分布式锁。这里只保管尚未释放的句柄。
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string Key, string Owner), ILockLease> held = new();

    public Task<bool> AcquireLockAsync(string key, TimeSpan ttl, string instance, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var lease = locks.TryAcquire($"{GetLockTableName()}:{key}");
        if (lease == null) return Task.FromResult(false);
        if (held.TryAdd((key, instance), lease)) return Task.FromResult(true);
        lease.Dispose();
        return Task.FromResult(false);
    }

    public Task RenewLockAsync(string key, TimeSpan ttl, string instance, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        held[(key, instance)].Lost.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task ReleaseLockAsync(string key, string instance, CancellationToken token = default)
    {
        if (held.TryRemove((key, instance), out var lease)) lease.Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        foreach (var key in held.Keys)
            if (held.TryRemove(key, out var lease)) lease.Dispose();
    }
}
