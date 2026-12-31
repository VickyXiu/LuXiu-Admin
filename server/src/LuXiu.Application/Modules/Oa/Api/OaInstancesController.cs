/// <summary>审批申请单接口。</summary>
[Route("api/v1/oa/instances")]
public sealed class OaInstancesController(OaProcessService service) : Api
{
    /// <summary>分页查询我的申请或本租户流程监控列表。</summary>
    /// <remarks>省略 scope 或传 MINE 查询本人发起的申请。scope=ALL 仅限持有 oa.monitor 权限的当前租户账号。</remarks>
    [HttpGet, RequirePermission("oa.instance.view", "oa.monitor")]
    public Result<Page<OaInstance>> List([FromQuery] Query q, string? state, string? scope) =>
        Send(service.Applications(q, state, scope));

    /// <summary>发起审批申请。</summary>
    [HttpPost, RequirePermission("oa.start")]
    public Result<OaInstance> Start(OaStartInput input) =>
        Send(service.Start(input));

    /// <summary>查看审批单、只读流程图和办理轨迹。</summary>
    /// <remarks>个人详情按本人参与的节点查看。scope=ALL 须具有 oa.monitor 权限，仅展示本租户只读监控详情，不能同时传 taskId 或 ccId。</remarks>
    [HttpGet("{id:long}"), RequirePermission("oa.instance.view", "oa.start", "oa.task.view", "oa.cc.view", "oa.monitor")]
    public Result<OaInstanceDetail> Detail(long id, long? taskId, long? ccId, string? scope) =>
        Send(service.Detail(id, taskId, ccId, scope));

    /// <summary>撤回未办结的申请。</summary>
    [HttpPost("{id:long}/withdraw"), RequirePermission("oa.instance.withdraw")]
    public Result<OaInstance> Withdraw(long id, OaActionInput input) =>
        Send(service.Withdraw(id, input));

    /// <summary>向当前审批人催办。</summary>
    [HttpPost("{id:long}/remind"), RequirePermission("oa.instance.remind")]
    public Result<OaInstance> Remind(long id, OaActionInput input) =>
        Send(service.Remind(id, input));

    /// <summary>修改被退回的申请并重新提交。</summary>
    [HttpPost("{id:long}/resubmit"), RequirePermission("oa.start")]
    public Result<OaInstance> Resubmit(long id, OaResubmitInput input) =>
        Send(service.Resubmit(id, input));

    /// <summary>获取审批单打印快照和可见表单数据。</summary>
    [HttpGet("{id:long}/print"), RequirePermission("oa.instance.print")]
    public Result<PrintRender> Print(long id, long? taskId, long? ccId) =>
        Send(service.Print(id, taskId, ccId, RequestLanguage.Resolve(Request)));

    /// <summary>按审批单查看权限下载已提交的证据原件。</summary>
    [HttpGet("{id:long}/evidence/{fileId:long}"), Produces("application/octet-stream")]
    [RequirePermission("oa.instance.view", "oa.start", "oa.task.view", "oa.cc.view", "oa.monitor")]
    [ProducesResponseType<FileStreamResult>(200)]
    public async Task<FileStreamResult> Evidence(long id, long fileId, string? scope, CancellationToken token)
    {
        var file = await service.Evidence(id, fileId, scope, token);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(file.Stream, "application/octet-stream", file.Name);
    }

    /// <summary>按审批单查看权限查询沟通评论。</summary>
    [HttpGet("{id:long}/comments"), RequirePermission("oa.instance.view", "oa.start", "oa.task.view", "oa.cc.view", "oa.monitor")]
    public Result<Page<OaComment>> Comments(long id, [FromQuery] Query q, string? scope) => Send(service.Comments(id, q, scope));

    /// <summary>发布评论并提醒指定的本单参与人。</summary>
    [HttpPost("{id:long}/comments"), RequirePermission("oa.instance.view", "oa.start", "oa.task.view", "oa.cc.view", "oa.monitor")]
    public Result<OaComment> Comment(long id, OaCommentInput input, string? scope) => Send(service.Comment(id, input, scope));

    /// <summary>流程监控人员强制转办指定待办，须填写原因。</summary>
    [HttpPost("{id:long}/force-transfer"), RequirePermission("oa.monitor")]
    public Result<OaInstance> ForceTransfer(long id, OaForceTransferInput input) => Send(service.Force(id, input));

    /// <summary>流程监控人员终止未办结审批单。</summary>
    [HttpPost("{id:long}/terminate"), RequirePermission("oa.monitor")]
    public Result<OaInstance> Terminate(long id, OaTerminateInput input) => Send(service.Terminate(id, input));

    /// <summary>流程监控人员跳转到指定发布节点。</summary>
    [HttpPost("{id:long}/jump"), RequirePermission("oa.monitor")]
    public Result<OaInstance> Jump(long id, OaJumpInput input) => Send(service.Jump(id, input));

    /// <summary>按定义导出本租户通用审批台账，跨版本仅取可见字段。</summary>
    [HttpGet("export"), RequirePermission("oa.monitor")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "text/csv")]
    public FileContentResult Export([FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] long definitionId,
        string? format, DateTime? from, DateTime? to) => service.Export(definitionId, format, from, to, English);

    /// <summary>按发起时间区间统计审批效能，时间区间为 UTC 左闭右开。</summary>
    [HttpGet("statistics"), RequirePermission("oa.monitor")]
    public Result<OaStatistics> Statistics(long? definitionId, DateTime? from, DateTime? to) =>
        Send(service.Statistics(definitionId, from, to));
}
