using Quartz;

namespace LuXiu.Core;

public sealed partial class TaskRegistryService
{
    private sealed class ManualJob(Database db, OperationsService tasks) : IJob
    {
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
        {
            var request = context.MergedJobDataMap[nameof(Command)] as Command
                ?? throw new JobExecutionException("Missing manual task command.");
            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, request.Stop);
                var tenant = db.Workspace(request.Owner);
                if (!Enabled(tenant)) throw Fault.Denied();
                db.SelectTenant(tenant);
                request.Result.TrySetResult(request.Retry is long retry
                    ? tasks.Retry(request.Id, retry, linked.Token)
                    : tasks.Trigger(request.Id, linked.Token));
            }
            catch (Exception ex) { request.Result.TrySetException(ex); }
            return ValueTask.CompletedTask;
        }
    }
}
