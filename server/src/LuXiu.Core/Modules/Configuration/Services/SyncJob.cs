using Quartz;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

public sealed partial class RegionSyncSchedulerService
{
    private sealed class SyncJob(RegionSyncSchedulerService worker, IHostApplicationLifetime lifetime) : IJob
    {
        public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
        {
            var job = context.MergedJobDataMap[nameof(Job)] as Job
                ?? throw new JobExecutionException("Missing region synchronization request.");
            using var lease = job.Lease;
            // 领取前由宿主在停机时释放，领取后由作业负责释放。
            job.Pending.Dispose();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.ApplicationStopping);
            await worker.ExecuteJob(job, stop.Token);
        }
    }
}
