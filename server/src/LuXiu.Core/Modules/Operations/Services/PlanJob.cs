using Quartz;

namespace LuXiu.Core;

public sealed partial class TaskRegistryService
{
    private sealed class PlanJob(Database db, OperationsService tasks) : IJob
    {
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
        {
            var plan = context.MergedJobDataMap[nameof(Plan)] as Plan
                ?? throw new JobExecutionException("Missing scheduled task plan.");
            if (TaskSchedule.ScheduledTime(context.Trigger, context.ScheduledFireTimeUtc) != context.ScheduledFireTimeUtc)
                return ValueTask.CompletedTask;
            var tenant = db.Workspace(plan.Owner);
            if (!Enabled(tenant)) return ValueTask.CompletedTask;
            db.SelectTenant(tenant);
            var next = TaskSchedule.ScheduledTime(context.Trigger, context.NextFireTimeUtc);
            tasks.Fire(plan.Id, plan.Definition, plan.Version, next?.UtcDateTime, cancellationToken);
            return ValueTask.CompletedTask;
        }
    }
}
