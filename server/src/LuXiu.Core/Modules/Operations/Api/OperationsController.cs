/// <summary>运行监控与定时任务接口。</summary>
[Route("api/v1/ops")]
public sealed class OperationsController(OperationsService service, OnlineUserService users) : Api
{
    /// <summary>查看主机、运行时、数据库及缓存状态。</summary>
    [HttpGet("overview"), RequirePermission("ops.view")]
    public Result<OpsOverview> Overview() => Send(service.Overview());
    /// <summary>查询在线用户会话。</summary>
    [HttpGet("online-users"), RequirePermission("ops.view")]
    public Result<Page<OnlineUser>> Online([FromQuery] Query q, long? tenantId, long? userId, DateTimeOffset? from, DateTimeOffset? to) => Send(users.List(q, tenantId, userId, from, to));
    /// <summary>单次查看在线会话的完整登录 IP 并登记审计。</summary>
    /// <param name="sid">当前租户的有效会话标识。</param>
    [HttpPost("online-users/{sid}/reveal-ip"), RequirePermission("audit.ip")]
    public Result<AuditAddress> RevealIp(string sid) => Send(users.RevealIp(sid));

    /// <summary>结束指定会话，禁止结束当前会话。</summary>
    [HttpPost("online-users/{sid}/kick"), RequirePermission("ops.manage")]
    public Result<bool> Kick(string sid)
    {
        users.Kick(sid);
        return Done();
    }
    /// <summary>分页查询定时任务。</summary>
    [HttpGet("tasks"), RequirePermission("ops.view")]
    public Result<Page<ScheduledTask>> Tasks([FromQuery] Query q) => Send(service.Tasks(q, English));
    /// <summary>分页查询指定任务的执行历史，包含抢锁跳过和失败记录。</summary>
    [HttpGet("tasks/{id:long}/logs"), RequirePermission("ops.view")]
    public Result<Page<ScheduledTaskLog>> Logs(long id, [FromQuery] ExecutionQuery query) => Send(service.Logs(id, query));

    /// <summary>手动执行一次指定任务。</summary>
    [ProducesResponseType<Result<ScheduledTask>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorBody>(StatusCodes.Status503ServiceUnavailable)]
    [HttpPost("tasks/{id:long}/trigger"), RequirePermission("ops.manage")]
    public async Task<Result<ScheduledTask>> Trigger(long id, CancellationToken cancellation) =>
        Send(OperationsService.Display(await service.Submit(id, null, cancellation), English));
    /// <summary>启用或停用定时任务。</summary>
    [HttpPut("tasks/{id:long}/status"), RequirePermission("ops.manage")]
    public Result<ScheduledTask> Status(long id, TaskStatusInput input) => Send(OperationsService.Display(service.SetStatus(id, input), English));

    /// <summary>更新定时任务计划。</summary>
    [HttpPut("tasks/{id:long}/schedule"), RequirePermission("ops.manage")]
    public Result<ScheduledTask> Schedule(long id, ScheduleInput input) => Send(OperationsService.Display(service.Schedule(id, input), English));

    /// <summary>读取单次任务执行详情。</summary>
    [HttpGet("tasks/{id:long}/logs/{logId:long}"), RequirePermission("ops.view")]
    public Result<ScheduledTaskLog> Execution(long id, long logId) => Send(service.Execution(id, logId));

    /// <summary>对本实例失败的运行日志补写重试一次。</summary>
    [HttpPost("tasks/{id:long}/logs/{logId:long}/retry"), RequirePermission("ops.manage")]
    public async Task<Result<ScheduledTask>> Retry(long id, long logId, CancellationToken stop) =>
        Send(OperationsService.Display(await service.Submit(id, logId, stop), English));

    /// <summary>重放该次执行的运行日志时间线，不重新执行任务。</summary>
    [HttpGet("tasks/{id:long}/logs/{logId:long}/replay"), RequirePermission("ops.view")]
    public Result<List<AuditLog>> Replay(long id, long logId, [FromServices] AuditService audit) =>
        Send(audit.Runtime(service.FindExecution(id, logId)));

    /// <summary>查看仍有效的在线会话。</summary>
    [HttpGet("online-users/{sid}"), RequirePermission("ops.view")]
    public Result<OnlineUser> OnlineDetail(string sid) => Send(users.Detail(sid));

    /// <summary>查询实例心跳与关联任务。</summary>
    [HttpGet("instances"), RequirePermission("ops.view")]
    public Result<InstanceStatus[]> Instances() => Send(service.Instances(English));

    /// <summary>查看实例资源与最近性能指标。</summary>
    [HttpGet("instances/{nodeId}"), RequirePermission("ops.view")]
    public Result<InstanceStatus> Instance(string nodeId) => Send(service.Instances(English, nodeId).SingleOrDefault() ?? throw Fault.Missing());

    /// <summary>读取服务性能与脱敏慢查询样本。</summary>
    [HttpGet("performance"), RequirePermission("ops.view")]
    public Result<Performance> Performance() => Send(service.Metrics());

    /// <summary>对比主库物理表列和实体定义。</summary>
    [HttpGet("/api/v1/operations/schema/tables"), RequirePermission("ops.view")]
    public Result<TableDiff[]> Tables(string? keyword) => Send(service.Tables(keyword));

    /// <summary>恢复企业巡检任务的全局计划和开关。</summary>
    [HttpPost("tasks/{id:long}/reset"), RequirePermission("ops.manage")]
    public Result<ScheduledTask> ResetTask(long id) => Send(OperationsService.Display(service.Reset(id), English));
}
