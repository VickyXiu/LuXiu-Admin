namespace LuXiu.Core;

/// <summary>在鉴权、筛选和分页之后合并联查结果，一次从主库解析日志所属租户。</summary>
internal static class LogTenantNameService
{
    internal static void Fill(Store main, IReadOnlyCollection<ScheduledTaskLog> tasks,
        IReadOnlyCollection<AuditLog>? logs = null, IEnumerable<long>? exportTargets = null)
    {
        logs ??= [];
        if (tasks.Count == 0 && logs.Count == 0) return;
        var names = TenantService.Names(main, tasks.Select(t => t.TenantId).Concat(logs.Select(l => l.TenantId))
            .Concat(exportTargets ?? []));
        foreach (var task in tasks) task.TenantName = names.GetValueOrDefault(task.TenantId);
        foreach (var log in logs)
        {
            log.TenantName = names.GetValueOrDefault(log.TenantId);
            if (exportTargets != null) log.TargetTenantName = names.GetValueOrDefault(log.TargetTenantId);
        }
    }
}
