using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Monitoring;
using DotNetCore.CAP.Persistence;

namespace LuXiu.Core;

// 实现 CAP 存储接口的一部分，不向 HTTP 暴露原始消息。
internal sealed partial class OracleCapStorage
{
    public IMonitoringApi GetMonitoringApi() => this;
    private string Table(MessageType type) => type == MessageType.Publish ? GetPublishedTableName() : GetReceivedTableName();

    private Task<MediumMessage?> Get(MessageType type, long id) => Use<MediumMessage?>(null, async db =>
    {
        var row = await db.Queryable<Entry>().AS(Table(type)).FirstAsync(x => x.Id == id);
        return row == null ? null : Read(row);
    });
    public Task<MediumMessage?> GetPublishedMessageAsync(long id) => Get(MessageType.Publish, id);
    public Task<MediumMessage?> GetReceivedMessageAsync(long id) => Get(MessageType.Subscribe, id);

    public Task<PagedQueryResult<MessageDto>> GetMessagesAsync(MessageQueryDto query) => Use(null, async db =>
    {
        var entries = db.Queryable<Entry>().AS(Table(query.MessageType))
            .WhereIF(!string.IsNullOrEmpty(query.StatusName), x => x.StatusName == query.StatusName)
            .WhereIF(!string.IsNullOrEmpty(query.Group), x => x.ConsumerGroup == query.Group)
            .WhereIF(!string.IsNullOrEmpty(query.Name), x => x.Topic.Contains(query.Name!))
            .WhereIF(!string.IsNullOrEmpty(query.Content), x => x.Content.Contains(query.Content!));
        RefAsync<int> total = 0;
        var result = await entries.OrderByDescending(x => x.Id).ToPageListAsync(query.CurrentPage + 1, query.PageSize, total);
        return new PagedQueryResult<MessageDto>
        {
            PageIndex = query.CurrentPage, PageSize = query.PageSize, Totals = total,
            Items = result.Select(x => new MessageDto
            {
                Id = x.Id.ToString(), Name = x.Topic, Version = x.MsgVersion, Group = x.ConsumerGroup, Content = x.Content,
                StatusName = x.StatusName, Added = x.Added, ExpiresAt = x.ExpiresAt, Retries = x.Retries
            }).ToArray()
        };
    });

    public async Task<StatisticsDto> GetStatisticsAsync() => new()
    {
        PublishedSucceeded = await PublishedSucceededCount(), ReceivedSucceeded = await ReceivedSucceededCount(),
        PublishedFailed = await PublishedFailedCount(), ReceivedFailed = await ReceivedFailedCount(),
        PublishedDelayed = await Count(MessageType.Publish, nameof(StatusName.Delayed))
    };

    private ValueTask<int> Count(MessageType type, string state) =>
        new(Use(null, db => db.Queryable<Entry>().AS(Table(type)).CountAsync(x => x.StatusName == state)));
    public ValueTask<int> PublishedFailedCount() => Count(MessageType.Publish, nameof(StatusName.Failed));
    public ValueTask<int> PublishedSucceededCount() => Count(MessageType.Publish, nameof(StatusName.Succeeded));
    public ValueTask<int> ReceivedFailedCount() => Count(MessageType.Subscribe, nameof(StatusName.Failed));
    public ValueTask<int> ReceivedSucceededCount() => Count(MessageType.Subscribe, nameof(StatusName.Succeeded));

    private Task<IDictionary<DateTime, int>> Hourly(MessageType type, string state) =>
        Use<IDictionary<DateTime, int>>(null, async db =>
        {
            var since = DateTime.Now.AddHours(-24);
            var dates = await db.Queryable<Entry>().AS(Table(type)).Where(x => x.StatusName == state && x.Added >= since)
                .Select(x => x.Added).ToListAsync();
            return dates.CountBy(x => x.Date.AddHours(x.Hour)).ToDictionary();
        });

    public Task<IDictionary<DateTime, int>> HourlySucceededJobs(MessageType type) => Hourly(type, nameof(StatusName.Succeeded));
    public Task<IDictionary<DateTime, int>> HourlyFailedJobs(MessageType type) => Hourly(type, nameof(StatusName.Failed));
}
