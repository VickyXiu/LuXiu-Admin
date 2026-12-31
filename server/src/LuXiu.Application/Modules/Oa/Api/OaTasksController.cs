/// <summary>审批办理与抄送接口。</summary>
[Route("api/v1/oa/tasks")]
public sealed class OaTasksController(OaProcessService service) : Api
{
    /// <summary>分页查询个人审批任务。</summary>
    [HttpGet, RequirePermission("oa.task.view")]
    public Result<Page<OaTaskItem>> List([FromQuery] Query q, string? state) =>
        Send(service.Tasks(q, state));

    /// <summary>按当前办理节点查询审批单。</summary>
    [HttpGet("{id:long}"), RequirePermission("oa.task.view")]
    public Result<OaInstanceDetail> Detail(long id) =>
        Send(service.TaskDetail(id));

    /// <summary>同意申请并提交可编辑字段。</summary>
    [HttpPost("{id:long}/approve"), RequirePermission("oa.task.approve")]
    public Result<OaInstance> Approve(long id, OaApproveInput input) =>
        Send(service.Approve(id, input));

    /// <summary>拒绝申请或反馈委派意见。</summary>
    [HttpPost("{id:long}/reject"), RequirePermission("oa.task.approve")]
    public Result<OaInstance> Reject(long id, OaRejectInput input) =>
        Send(service.Reject(id, input));

    /// <summary>查询可退回的发起及历史审批节点。</summary>
    [HttpGet("{id:long}/return-nodes"), RequirePermission("oa.task.approve")]
    public Result<OaReturnNode[]> ReturnNodes(long id) =>
        Send(service.ReturnNodes(id));

    /// <summary>退回到选定的历史节点。</summary>
    [HttpPost("{id:long}/return"), RequirePermission("oa.task.approve")]
    public Result<OaInstance> Return(long id, OaReturnInput input) =>
        Send(service.Return(id, input));

    /// <summary>转办当前审批任务。</summary>
    [HttpPost("{id:long}/transfer"), RequirePermission("oa.task.transfer")]
    public Result<OaInstance> Transfer(long id, OaAssignInput input) =>
        Send(service.Assign(id, input, "TRANSFER"));

    /// <summary>委派他人提供审批意见。</summary>
    [HttpPost("{id:long}/delegate"), RequirePermission("oa.task.delegate")]
    public Result<OaInstance> Delegate(long id, OaAssignInput input) =>
        Send(service.Assign(id, input, "DELEGATE"));

    /// <summary>在本人办理前加签。</summary>
    [HttpPost("{id:long}/add-before"), RequirePermission("oa.task.sign")]
    public Result<OaInstance> AddBefore(long id, OaAssignInput input) =>
        Send(service.Assign(id, input, "ADD_BEFORE"));

    /// <summary>在本人办理后加签。</summary>
    [HttpPost("{id:long}/add-after"), RequirePermission("oa.task.sign")]
    public Result<OaInstance> AddAfter(long id, OaAssignInput input) =>
        Send(service.Assign(id, input, "ADD_AFTER"));

    /// <summary>移除同一节点未办理的签署人。</summary>
    [HttpPost("{id:long}/remove-sign"), RequirePermission("oa.task.sign")]
    public Result<OaInstance> RemoveSign(long id, OaRemoveSignInput input) =>
        Send(service.RemoveSigner(id, input));

    /// <summary>将审批单抄送给指定账号。</summary>
    [HttpPost("{id:long}/cc"), RequirePermission("oa.task.cc")]
    public Result<OaInstance> SendCopies(long id, OaCcInput input) =>
        Send(service.SendCopies(id, input));

    /// <summary>查询抄送给我的审批单。</summary>
    [HttpGet("cc"), RequirePermission("oa.cc.view")]
    public Result<Page<OaCcItem>> Copies([FromQuery] Query q, bool? unread) =>
        Send(service.Copies(q, unread));

    /// <summary>根据抄送通知查看个人可见的审批内容。</summary>
    [HttpGet("cc/{id:long}"), RequirePermission("oa.cc.view")]
    public Result<OaInstanceDetail> CopyDetail(long id) => Send(service.CopyDetail(id));

    /// <summary>将个人抄送标记为已读。</summary>
    [HttpPut("cc/{id:long}/read"), RequirePermission("oa.cc.view")]
    public Result<OaCc> ReadCopy(long id) =>
        Send(service.MarkRead(id));

    /// <summary>上传本人当前待办的佐证或手写签名原件。</summary>
    [HttpPost("{id:long}/evidence"), RequirePermission("oa.task.approve"), Consumes("multipart/form-data")]
    public async Task<Result<FileObject>> Evidence(long id, [FromForm] AvatarInput input, CancellationToken cancellation) =>
        Send(await service.Upload(id, input.File, cancellation));

    /// <summary>签收候选池任务，其他候选人的同批待办同步收起。</summary>
    [HttpPost("{id:long}/claim"), RequirePermission("oa.task.approve")]
    public Result<OaInstance> Claim(long id, OaActionInput input) => Send(service.Claim(id, input, true));

    /// <summary>释放本人尚未办理的已签收任务。</summary>
    [HttpPost("{id:long}/unclaim"), RequirePermission("oa.task.approve")]
    public Result<OaInstance> Unclaim(long id, OaActionInput input) => Send(service.Claim(id, input, false));

    /// <summary>逐项同意待办，跳过需要补填字段或手写签名的任务。</summary>
    [HttpPost("batch-approve"), RequirePermission("oa.task.approve")]
    public Result<OaBatchResult[]> BatchApprove(OaBatchInput input) => Send(service.Batch(input));
}
