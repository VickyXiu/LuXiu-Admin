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
        return new CronExpression(string.Join(' ', fields)) { TimeZone = zone };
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
            return Cron(expression, zone).GetNextValidTimeAfter(utc)?.UtcDateTime ?? throw Invalid();
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException) { throw Invalid(); }
    }

    internal static ITrigger Trigger(ScheduledTask task, TimeZoneInfo zone, JobKey key, DateTime due)
    {
        var builder = TriggerBuilder.Create().WithIdentity(key.Name, key.Group).ForJob(key)
            .StartAt(DateTime.SpecifyKind(due, DateTimeKind.Utc));
        if (task.IntervalMs is int interval)
        {
            var simple = SimpleScheduleBuilder.Create().WithInterval(TimeSpan.FromMilliseconds(interval)).RepeatForever();
            return builder.WithSchedule(task.MisfirePolicy switch
            {
                "FIRE_ONCE" => simple.WithMisfireHandlingInstructionNowWithExistingCount(),
                "IGNORE" or "SKIP" => simple.WithMisfireHandlingInstructionNextWithExistingCount(),
                _ => simple
            }).Build();
        }

        var cron = CronScheduleBuilder.CronSchedule(Cron(task.CronExpression, zone));
        return builder.WithSchedule(task.MisfirePolicy switch
        {
            "FIRE_ONCE" => cron.WithMisfireHandlingInstructionFireAndProceed(),
            "IGNORE" or "SKIP" => cron.WithMisfireHandlingInstructionDoNothing(),
            _ => cron
        }).Build();
    }
}
