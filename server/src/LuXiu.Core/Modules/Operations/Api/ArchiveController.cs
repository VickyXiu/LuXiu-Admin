/// <summary>日志归档策略与在线运行日志。</summary>
[Route("api/v1/audit")]
public sealed class ArchiveController(LogArchiveService archives, OperationsService tasks, AuditService audits, RuntimeSettingService settings) : Api
{
    /// <summary>查看日志保留策略。</summary>
    [HttpGet("archive-settings"), RequirePermission("audit.view", "ops.manage")]
    public Result<LogArchiveSetting> Get() => Send(archives.Settings);

    /// <summary>设置审计和运行日志在线保留期。</summary>
    [HttpPut("archive-settings"), RequirePermission("ops.manage")]
    public Result<LogArchiveSetting> Save(ArchiveInput input) => Send(archives.Save(input));

    /// <summary>持有分布式任务锁后立即归档。</summary>
    [HttpPost("archive-settings/run"), RequirePermission("ops.manage")]
    public Result<ArchiveSummary> Archive(CancellationToken cancellation) => Send(JsonSerializer.Deserialize<ArchiveSummary>(
        tasks.Trigger(archives.Task.Id, cancellation).LastMessage, JsonSerializerOptions.Web)!);

    /// <summary>按时间、级别、关键字和追踪标识检索运行日志。</summary>
    [HttpGet("runtime-logs"), RequirePermission("audit.view")]
    public Result<Page<AuditLog>> Runtime([FromQuery] RuntimeQuery query)
    {
        query.LogType = "RUNTIME";
        return Send(audits.Logs(query));
    }

    /// <summary>读取日志归档来源和运行设置范围。</summary>
    [HttpGet("archive-settings/limits"), RequirePermission("audit.view", "ops.manage")]
    public Result<ArchiveLimits> Limits() => Send(new ArchiveLimits(1, 3650, settings.Zone.Id,
        ["AUDIT", "RUNTIME", "OPEN_API", "TASK"], settings.Number("log_archive.batch_size"), settings.Number("log_archive.max_run_seconds")));

    /// <summary>恢复全局归档策略和关联计划。</summary>
    [HttpPost("archive-settings/reset"), RequirePermission("ops.manage")]
    public Result<LogArchiveSetting> Reset() => Send(archives.Reset());
}
