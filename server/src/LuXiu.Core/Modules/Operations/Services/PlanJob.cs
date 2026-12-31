using Quartz;

namespace LuXiu.Core;

public sealed partial class TaskRegistryService
{
    private sealed class PlanJob(Database db, OperationsService tasks) : IJob
    {
        public Task Execute(IJobExecutionContext context)
        {
            var plan = (Plan)context.MergedJobDataMap[nameof(Plan)];
            var tenant = db.Workspace(plan.Owner);
            if (!Enabled(tenant)) return Task.CompletedTask;
            db.SelectTenant(tenant);
            tasks.Fire(plan.Id, plan.Definition, plan.Version, context.NextFireTimeUtc?.UtcDateTime, context.CancellationToken);
            return Task.CompletedTask;
        }
    }
}
