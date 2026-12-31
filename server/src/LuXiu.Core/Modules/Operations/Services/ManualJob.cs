using Quartz;

namespace LuXiu.Core;

public sealed partial class TaskRegistryService
{
    private sealed class ManualJob(Database db, OperationsService tasks) : IJob
    {
        public Task Execute(IJobExecutionContext context)
        {
            var request = (Command)context.MergedJobDataMap[nameof(Command)];
            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, request.Stop);
                var tenant = db.Workspace(request.Owner);
                if (!Enabled(tenant)) throw Fault.Denied();
                db.SelectTenant(tenant);
                request.Result.TrySetResult(request.Retry is long retry
                    ? tasks.Retry(request.Id, retry, linked.Token)
                    : tasks.Trigger(request.Id, linked.Token));
            }
            catch (Exception ex) { request.Result.TrySetException(ex); }
            return Task.CompletedTask;
        }
    }
}
