using Quartz;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Core;

public sealed partial class RegionSyncSchedulerService
{
    private sealed class SyncJob(RegionSyncSchedulerService worker, IHostApplicationLifetime lifetime) : IJob
    {
        public async Task Execute(IJobExecutionContext context)
        {
            var job = (Job)context.MergedJobDataMap[nameof(Job)];
            using var lease = job.Lease;
            // 领取前由宿主在停机时释放，领取后由作业负责释放。
            job.Pending.Dispose();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, lifetime.ApplicationStopping);
            await worker.ExecuteJob(job, stop.Token);
        }
    }
}
