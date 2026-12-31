namespace LuXiu.Core;

/// <summary>在调用方的参数事务内同步相关任务，保留独立修改的开关、备注和错过触发策略。</summary>
public sealed class ScheduleSettingService(Database db, TimeProvider clock, RuntimeSettingService runtimeSettings)
{
    private Store Main => db.Context;

    /// <summary>按间隔参数或归档时区重新计算相关计划。</summary>
    public void Apply(string parameter, string value)
    {
        var interval = parameter != "log_archive.zone";
        var code = parameter == ParameterSeed.ApprovalInterval ? ScheduledTaskSeed.Approval : ScheduledTaskSeed.Mail;
        var zone = interval ? runtimeSettings.Zone : TimeZoneInfo.FindSystemTimeZoneById(value);
        var tasks = TaskProgress.Read(Main).Where(t => !interval || t.Code == code);
        foreach (var task in tasks)
        {
            if (interval) task.CronExpression = value + "ms";
            else if (task.CronExpression.EndsWith("ms", StringComparison.Ordinal)) continue;
            task.NextRunAt = task.Status == 1 ? TaskSchedule.Next(task.CronExpression, clock.GetUtcNow().UtcDateTime, zone) : null;
            Main.SaveSetting(task, task.Version);
        }
    }

    /// <summary>仅回收仍与原参数联动的审批计划。</summary>
    public void RestoreApprovalSchedule(string previous)
    {
        var task = TaskProgress.Read(Main).Single(t => t.Code == ScheduledTaskSeed.Approval);
        if (!task.IsOverridden || task.CronExpression != previous + "ms") return;
        var baseline = Main.Global.Get<ScheduledTask>(task.Id);
        if ((task.Status, task.MisfirePolicy, task.Remark) == (baseline.Status, baseline.MisfirePolicy, baseline.Remark))
        {
            Main.Reset(task);
            return;
        }
        task.CronExpression = baseline.CronExpression;
        task.NextRunAt = task.Status == 1
            ? TaskSchedule.Next(task.CronExpression, clock.GetUtcNow().UtcDateTime, runtimeSettings.Zone) : null;
        Main.SaveSetting(task, task.Version);
    }
}
