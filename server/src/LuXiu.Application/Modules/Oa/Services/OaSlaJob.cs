using Microsoft.Extensions.Logging;

namespace LuXiu.Application;

/// <summary>沿用调度器已选中的物理库与租户，单条失败不回滚其它审批单。</summary>
internal sealed class OaSlaJob(Database db, TimeProvider clock, InboxService inbox, OaWebhookService hooks, OaWorkflowService workflows, ILogger<OaSlaJob> logger)
    : IApprovalSchedule
{
    public int Run(CancellationToken cancellation)
    {
        var store = db.Context;
        var now = clock.GetUtcNow().UtcDateTime;
        var failures = 0;
        OaCandidateService? candidates = null;
        long cursor = 0;
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            var due = store.Rows<OaTask>().Where(t => t.Id > cursor && t.Status == "PENDING" && t.DueAt <= now && t.TimeoutAt == null)
                .OrderBy(t => t.Id).Take(100).Select(t => new { t.Id, t.InstanceId }).ToList();
            if (due.Count == 0) break;
            candidates ??= new(store, Access.TenantMenus(db, db.Workspace(store.Owner)));
            foreach (var task in due)
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    store.Atomic(() =>
                    {
                        var row = store.Get<OaInstance>(task.InstanceId);
                        var system = new User { Id = Actor.System.Id, RealName = Actor.System.Name, TenantId = store.Owner };
                        var runtime = new OaRuntimeService(store, system, now, inbox, candidates, hooks, workflows, row, store.Get<OaVersion>(row.ProcessVersionId));
                        if (runtime.ApplyDeadline(task.Id)) runtime.Commit();
                        return true;
                    });
                }
                catch (Exception error) when (!cancellation.IsCancellationRequested)
                {
                    failures++;
                    logger.LogWarning("Approval deadline processing failed for {Tenant}/{TaskId} ({Type})",
                        store.Owner, task.Id, error.GetType().Name);
                }
            }
            cursor = due[^1].Id;
        }
        return failures;
    }
}
