using System.Globalization;

namespace LuXiu.Application;

/// <summary>用工作台的本地日界线筛选 UTC 日志，所有查询均通过当前租户的 Store。</summary>
internal sealed class WorkbenchMetricsService(Store store, DateTimeOffset now)
{
    private const int Days = 7;
    private readonly DateTime firstDate = now.Date.AddDays(1 - Days);
    private DateTime Start { get; } = new DateTimeOffset(now.Date, now.Offset).UtcDateTime.AddDays(1 - Days);
    private DateTime End => Start.AddDays(Days);

    // 归档保留原始 UTC 时间。上海日界线落在整点，按 ISO 小时聚合即可，不把日志正文读回工作台。
    private IEnumerable<(DateTime Day, string Key, int Count)> Archived(
        ISugarQueryable<LogArchive> source, string timeField, string keyField)
    {
        const string hour = "yyyy-MM-dd'T'HH";
        var first = Start.ToString(hour, CultureInfo.InvariantCulture);
        var last = End.AddHours(-1).ToString(hour, CultureInfo.InvariantCulture);
        var grouped = source.Where(x => x.ArchivedAt >= Start)
            .Select(x => new
            {
                UtcHour = SqlFunc.Substring(SqlFunc.Replace(SqlFunc.JsonField(x.Payload, timeField), "\"", ""), 0, 13),
                Key = keyField == "logType" ? x.LogType : SqlFunc.Replace(SqlFunc.JsonField(x.Payload, keyField), "\"", "")
            }).MergeTable()
            .Where(x => SqlFunc.Between(x.UtcHour, first, last))
            .GroupBy(x => new { x.UtcHour, x.Key })
            .Select(x => new { x.UtcHour, x.Key, Count = SqlFunc.AggregateCount(x.Key) })
            .ToList();
        foreach (var row in grouped)
        {
            var utc = DateTime.ParseExact(row.UtcHour, hour, CultureInfo.InvariantCulture);
            yield return (utc.Add(now.Offset).Date, row.Key, row.Count);
        }
    }

    internal List<WorkActivityDay> Activity()
    {
        var offset = (int)now.Offset.TotalMinutes;
        var counts = store.Rows<AuditLog>()
            .Where(x => x.CreatedAt >= Start && x.CreatedAt < End && (x.LogType == "LOGIN" || x.LogType == "OPERATION"))
            .GroupBy(x => new { Day = x.CreatedAt.AddMinutes(offset).Date, x.LogType })
            .Select(x => new { Day = x.CreatedAt.AddMinutes(offset).Date, x.LogType, Count = SqlFunc.AggregateCount(x.Id) })
            .ToList().ToDictionary(x => (x.Day, x.LogType!), x => x.Count);

        var archive = store.Rows<LogArchive>().Where(x => x.LogType == "LOGIN" || x.LogType == "OPERATION");
        foreach (var (day, kind, count) in Archived(archive, "createdAt", "logType"))
            counts[(day, kind)] = counts.GetValueOrDefault((day, kind)) + count;
        return Enumerable.Range(0, Days).Select(i =>
        {
            var date = firstDate.AddDays(i);
            return new WorkActivityDay(DateOnly.FromDateTime(date), counts.GetValueOrDefault((date, "LOGIN")),
                counts.GetValueOrDefault((date, "OPERATION")));
        }).ToList();
    }

    internal WorkTaskHealth TaskHealth()
    {
        var counts = store.Rows<ScheduledTaskLog>()
            .Where(x => x.StartedAt >= Start && x.StartedAt < End && (x.Status == "SUCCESS" || x.Status == "FAILED"))
            .GroupBy(x => x.Status)
            .Select(x => new { x.Status, Count = SqlFunc.AggregateCount(x.Id) })
            .ToList().ToDictionary(x => x.Status, x => x.Count);
        var archive = store.Rows<LogArchive>().Where(x => x.LogType == "TASK");
        foreach (var (_, kind, count) in Archived(archive, "startedAt", "status"))
            if (kind is "SUCCESS" or "FAILED")
                counts[kind] = counts.GetValueOrDefault(kind) + count;
        var succeeded = counts.GetValueOrDefault("SUCCESS");
        var failed = counts.GetValueOrDefault("FAILED");
        var total = succeeded + failed;
        return new(total, succeeded, failed,
            total == 0 ? null : Math.Round(100m * succeeded / total, 2, MidpointRounding.AwayFromZero));
    }

    internal List<QuickReport> QuickReports(List<QuickReport> visible, long actor)
    {
        if (visible.Count == 0) return [];
        var counts = store.Rows<AuditLog>().Where(l => l.OperatorId == actor && l.CreatedAt >= Start && l.CreatedAt < End &&
                l.Resource == "Reports" && l.Action == "QUERY" && l.StatusCode >= 200 && l.StatusCode < 300)
            .GroupBy(l => l.RequestPath)
            .Select(l => new { l.RequestPath, Count = SqlFunc.AggregateCount(l.Id) })
            .ToList().ToDictionary(l => l.RequestPath, l => l.Count);
        var archive = store.Rows<LogArchive>().Where(x => x.LogType == "OPERATION" &&
            SqlFunc.ToInt64(SqlFunc.JsonField(x.Payload, "operatorId")) == actor &&
            SqlFunc.Between(SqlFunc.ToInt32(SqlFunc.JsonField(x.Payload, "statusCode")), 200, 299) &&
            SqlFunc.Replace(SqlFunc.JsonField(x.Payload, "action"), "\"", "") == "QUERY" &&
            SqlFunc.Replace(SqlFunc.JsonField(x.Payload, "resource"), "\"", "") == "Reports");
        foreach (var (_, path, count) in Archived(archive, "createdAt", "requestPath"))
            counts[path] = counts.GetValueOrDefault(path) + count;
        // 仅统计本人成功查询。同频次时保留候选报表的更新时间、标识降序。
        return visible.OrderByDescending(r => counts.GetValueOrDefault($"/api/v1/reports/{r.Id}/query")).Take(6).ToList();
    }
}
