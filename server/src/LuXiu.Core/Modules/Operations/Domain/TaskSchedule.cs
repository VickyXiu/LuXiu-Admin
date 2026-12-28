using Cronos;

namespace LuXiu.Core;

/// <summary>计算六段 Cron 或毫秒间隔的下一次 UTC 触发时刻，拒绝无效日期和无界表达式。</summary>
public static class TaskSchedule
{
    private static Fault Invalid() => new(ErrorCodes.TaskScheduleInvalid);

    /// <summary>计算严格晚于指定时刻的下一次触发点。数据库读出的无时区时间也表示 UTC。</summary>
    public static DateTime Next(string expression, DateTime utc, TimeZoneInfo zone)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 120) throw Invalid();
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        try
        {
            if (expression.EndsWith("ms", StringComparison.Ordinal))
                return int.TryParse(expression[..^2], out var ms) && ms > 0 ? utc.AddMilliseconds(ms) : throw Invalid();
            if (expression.TrimStart().StartsWith('@')) throw Invalid();
            return CronExpression.Parse(expression, CronFormat.IncludeSeconds).GetNextOccurrence(utc, zone)
                ?? throw Invalid();
        }
        catch (CronFormatException) { throw Invalid(); }
        catch (ArgumentOutOfRangeException) { throw Invalid(); }
    }
}
