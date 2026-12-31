using System.Globalization;
using System.Text.RegularExpressions;
using Quartz;

namespace LuXiu.Core;

/// <summary>用同一份 Quartz 定义计算下次执行时间并生成触发器。</summary>
public static class TaskSchedule
{
    private static Fault Invalid() => new(ErrorCodes.TaskScheduleInvalid);

    // 对外一直使用六段、周日为 0 或 7 的 Cron。Quartz 的周日为 1，且日期与星期中有一个必须是 ?。
    private static CronExpression Cron(string expression, TimeZoneInfo zone)
    {
        var fields = expression.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 6) throw Invalid();
        if (fields[5] == "*" && fields[3] != "?") fields[5] = "?";
        else if (fields[3] == "*") fields[3] = "?";
        if (fields[5] != "?")
        {
            // 0 和 7 都表示周日。整周范围不能折叠成 Quartz 的 1-1。
            fields[5] = Regex.Replace(fields[5], @"(?<!\d)0-7(?=[,/]|$)", "*");
            fields[5] = Regex.Replace(fields[5], @"(?<![/#\d])\d+", m =>
                int.TryParse(m.Value, out var day) && day is >= 0 and <= 7
                    ? (day % 7 + 1).ToString(CultureInfo.InvariantCulture) : throw Invalid());
        }
        return new CronExpression(string.Join(' ', fields), zone);
    }

    /// <summary>计算严格晚于指定时刻的下一次触发点。无时区的数据库时间表示 UTC。</summary>
    public static DateTime Next(string expression, DateTime utc, TimeZoneInfo zone)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 120) throw Invalid();
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        try
        {
            if (expression.EndsWith("ms", StringComparison.Ordinal))
                return int.TryParse(expression[..^2], out var ms) && ms > 0 ? utc.AddMilliseconds(ms) : throw Invalid();
            var cron = Cron(expression, zone);
            var next = cron.GetNextValidTimeAfter(utc) ?? throw Invalid();
            return IsGapAdjustment(cron.CronExpressionString, zone, next)
                ? cron.GetNextValidTimeAfter(next)?.UtcDateTime ?? throw Invalid()
                : next.UtcDateTime;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException) { throw Invalid(); }
    }

    // Quartz 4 将春季跳时中不存在的时刻顺延到跳时结束。业务约定跳过该次，
    // 但同一表达式若也匹配跳时后的整点，仍应按时执行。
    private static bool IsGapAdjustment(string expression, TimeZoneInfo zone, DateTimeOffset time)
    {
        if (!zone.SupportsDaylightSavingTime || zone.GetUtcOffset(time) <= zone.GetUtcOffset(time.AddSeconds(-1))) return false;
        var local = TimeZoneInfo.ConvertTime(time, zone).DateTime;
        return !new CronExpression(expression, TimeZoneInfo.Utc).IsSatisfiedBy(new DateTimeOffset(local, TimeSpan.Zero));
    }

    internal static DateTimeOffset? ScheduledTime(ITrigger trigger, DateTimeOffset? time) =>
        trigger is ICronTrigger { CronExpressionString: { } expression } cron && time is { } instant &&
        IsGapAdjustment(expression, cron.TimeZone, instant)
            ? trigger.GetFireTimeAfter(instant) : time;

    internal static ITrigger Trigger(ScheduledTask task, TimeZoneInfo zone, JobKey key, DateTime due)
    {
        var builder = TriggerBuilder.Create().WithIdentity(key.Name, key.Group).ForJob(key)
            .StartAt(DateTime.SpecifyKind(due, DateTimeKind.Utc));
        if (task.IntervalMs is int interval)
        {
            var simple = SimpleScheduleBuilder.Create().WithInterval(TimeSpan.FromMilliseconds(interval)).RepeatForever();
            return builder.WithSchedule(simple.WithMisfireInstruction(task.MisfirePolicy switch
            {
                "FIRE_ONCE" => SimpleTriggerMisfireInstruction.NowWithExistingCount,
                "IGNORE" or "SKIP" => SimpleTriggerMisfireInstruction.NextWithExistingCount,
                _ => SimpleTriggerMisfireInstruction.SmartPolicy
            })).Build();
        }

        var cron = CronScheduleBuilder.Create(Cron(task.CronExpression, zone));
        return builder.WithSchedule(cron.WithMisfireInstruction(task.MisfirePolicy switch
        {
            "FIRE_ONCE" => CronTriggerMisfireInstruction.FireAndProceed,
            "IGNORE" or "SKIP" => CronTriggerMisfireInstruction.DoNothing,
            _ => CronTriggerMisfireInstruction.SmartPolicy
        })).Build();
    }
}
