using DotNetCore.CAP;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Monitoring;
using DotNetCore.CAP.Persistence;
using System.Globalization;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Microsoft.Extensions.Options;

namespace LuXiu.Core;

/// <summary>
/// CAP 的单例存储入口。共享库只访问一次，独立库以可信租户编号解析连接，绝不把连接串发往消息中间件。
/// 表结构、事务落库、消息状态和重试筛选均由原生存储提供程序负责。
/// </summary>
internal sealed class CapStorage(CapDatabases databases, EventPump pending, IOptions<CapOptions> options,
    IEnumerable<IConnectionMultiplexer> connections, ILogger<CapStorage> logger) : IDataStorage
{
    internal const string DatabaseHeader = "luxiu-database";
    private IDataStorage Main => databases.Main.Messages;

    private IDataStorage For(Message message)
    {
        if (!message.Headers.TryGetValue(DatabaseHeader, out var text) || !long.TryParse(text, out var id) || id < 0)
            throw new InvalidOperationException("Missing message database.");
        return databases.Resolve(id).Messages;
    }

    public async Task<MediumMessage> StoreMessageAsync(string name, Message content, object? transaction = null)
    {
        var backend = For(content);
        var message = await backend.StoreMessageAsync(name, content, transaction).ConfigureAwait(false);
        if (transaction != null && content.Headers.ContainsKey(Headers.DelayTime))
        {
            // 即使在业务提交后、CAP 唤醒前进程退出，延迟消息也不能被当成立即消息重发。
            message.ExpiresAt = DateTime.Parse(content.Headers[Headers.SentTime]!, CultureInfo.InvariantCulture);
            await backend.ChangePublishStateAsync(message, StatusName.Delayed, transaction).ConfigureAwait(false);
        }
        return message;
    }

    public Task<MediumMessage> StoreReceivedMessageAsync(string name, string group, Message content) =>
        For(content).StoreReceivedMessageAsync(name, group, content);

    public Task StoreReceivedExceptionMessageAsync(string name, string group, string content) =>
        Main.StoreReceivedExceptionMessageAsync(name, group, content);

    public async Task ChangePublishStateAsync(MediumMessage message, StatusName state, object? transaction = null)
    {
        await For(message.Origin).ChangePublishStateAsync(message, state, transaction).ConfigureAwait(false);
        if (Terminal(message, state))
            pending.Acknowledge(message.Origin.GetId(), published: true, failed: state == StatusName.Failed);
    }

    public async Task ChangeReceiveStateAsync(MediumMessage message, StatusName state)
    {
        await For(message.Origin).ChangeReceiveStateAsync(message, state).ConfigureAwait(false);
        if (Terminal(message, state)) pending.Acknowledge(message.Origin.GetId(), published: false);
    }

    private bool Terminal(MediumMessage message, StatusName state) =>
        state == StatusName.Succeeded || state == StatusName.Failed && message.Retries >= options.Value.FailedRetryCount;

    private async Task<IEnumerable<MediumMessage>> Retry(Func<IDataStorage, Task<IEnumerable<MediumMessage>>> read)
    {
        List<MediumMessage> items = [];
        await databases.Visit(async (store, _) => items.AddRange(await read(store.Messages).ConfigureAwait(false))).ConfigureAwait(false);
        return items;
    }

    public Task<IEnumerable<MediumMessage>> GetPublishedMessagesOfNeedRetry(TimeSpan lookbackSeconds) =>
        Retry(storage => storage.GetPublishedMessagesOfNeedRetry(lookbackSeconds));

    public Task<IEnumerable<MediumMessage>> GetReceivedMessagesOfNeedRetry(TimeSpan lookbackSeconds) =>
        Retry(storage => storage.GetReceivedMessagesOfNeedRetry(lookbackSeconds));

    public Task ScheduleMessagesOfDelayedAsync(Func<object, IEnumerable<MediumMessage>, Task> scheduleTask, CancellationToken token = default) =>
        databases.Visit((store, _) => store.Messages.ScheduleMessagesOfDelayedAsync(scheduleTask, token), token);

    public Task ChangePublishStateToDelayedAsync(string[] ids) =>
        databases.Visit((store, _) => store.Messages.ChangePublishStateToDelayedAsync(ids));

    public async Task<int> DeleteExpiresAsync(string table, DateTime timeout, int batchCount = 1000, CancellationToken token = default)
    {
        // CAP 按返回值循环收集并把异常记为错误。宿主主动取消代表本轮结束，未清理的数据留待下轮。
        try { return await CollectBatch(table, timeout, batchCount, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return 0; }
    }

    private async Task<int> CollectBatch(string table, DateTime timeout, int batchCount, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var published = table == databases.Main.Tables.GetPublishedTableName();
        var count = 0;
        await databases.Visit(async (store, physical) =>
        {
            var name = published ? store.Tables.GetPublishedTableName() : store.Tables.GetReceivedTableName();
            count += await store.Messages.DeleteExpiresAsync(name, timeout, batchCount, token).ConfigureAwait(false);
            if (published) return;

            // CAP 的物理库级清理也负责过期幂等凭据，保留时间覆盖成功、失败和宕机恢复窗口。
            var retention = Math.Max(options.Value.SucceedMessageExpiredAfter, options.Value.FailedMessageExpiredAfter);
            var cutoff = DateTime.UtcNow.AddSeconds(-retention - options.Value.FallbackWindowLookbackSeconds);
            var query = physical.Rows<EventReceipt>();
            if (physical.Owner == Store.System) query = query.ClearFilter<ITenantIdFilter>();
            var ids = await query.Where(row => row.HandledAt < cutoff).OrderBy(row => row.HandledAt)
                .Take(batchCount).Select(row => row.Id).ToListAsync(token).ConfigureAwait(false);
            if (ids.Count > 0)
                await physical.Db.Deleteable<EventReceipt>().Where(row => ids.Contains(row.Id) && row.HandledAt < cutoff)
                    .ExecuteCommandAsync(token).ConfigureAwait(false);
        }, token).ConfigureAwait(false);
        if (!published && connections.SingleOrDefault() is { } redis)
        {
            try
            {
                var key = $"{options.Value.TopicNamePrefix}.{DomainMessage.Topic}";
                await TrimAcknowledged(redis, key, DateTimeOffset.UtcNow.AddSeconds(-options.Value.SucceedMessageExpiredAfter))
                    .ConfigureAwait(false);
            }
            catch (RedisException error)
            {
                logger.LogWarning("Could not trim acknowledged CAP stream entries ({ErrorType})", error.GetType().Name);
            }
        }
        return count;
    }

    // XACK 仅确认消费。Redis 8.2 起可在服务端原子地只清除所有消费组均已确认的过期消息。
    internal static async Task TrimAcknowledged(IConnectionMultiplexer redis, RedisKey stream, DateTimeOffset before)
    {
        var db = redis.GetDatabase();
        var endpoint = await db.IdentifyEndpointAsync(stream).ConfigureAwait(false);
        if (endpoint == null || redis.GetServer(endpoint).Version < new Version(8, 2)) return;
        await db.StreamTrimByMinIdAsync(stream, before.ToUnixTimeMilliseconds() + "-0", false, null,
            StreamTrimMode.Acknowledged).ConfigureAwait(false);
    }

    // CAP 的集群维护锁及管理面始终归宿主，企业侧不开放 CAP Dashboard。
    public Task<bool> AcquireLockAsync(string key, TimeSpan ttl, string instance, CancellationToken token = default) =>
        Main.AcquireLockAsync(key, ttl, instance, token);
    public Task ReleaseLockAsync(string key, string instance, CancellationToken token = default) =>
        Main.ReleaseLockAsync(key, instance, token);
    public Task RenewLockAsync(string key, TimeSpan ttl, string instance, CancellationToken token = default) =>
        Main.RenewLockAsync(key, ttl, instance, token);
    public Task<int> DeleteReceivedMessageAsync(long id) => Main.DeleteReceivedMessageAsync(id);
    public Task<int> DeletePublishedMessageAsync(long id) => Main.DeletePublishedMessageAsync(id);
    public IMonitoringApi GetMonitoringApi() => Main.GetMonitoringApi();
}
