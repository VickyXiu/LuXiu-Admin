/// <summary>审批流程设计与发布接口。</summary>
[Route("api/v1/oa/definitions")]
public sealed class OaDefinitionsController(OaDefinitionService service, OaProcessService processes) : Api
{
    /// <summary>查询审批流程草稿。</summary>
    [HttpGet, RequirePermission("oa.definition.view")]
    public Result<Page<OaDefinition>> List([FromQuery] Query q, string? category) =>
        Send(service.List(q, category));

    /// <summary>查询审批流程详情。</summary>
    [HttpGet("{id:long}"), RequirePermission("oa.definition.view")]
    public Result<OaDefinitionDetail> Detail(long id) =>
        Send(service.Detail(id));

    /// <summary>保存新的审批流程草稿。</summary>
    [HttpPost, RequirePermission("oa.definition.manage")]
    public Result<OaDefinition> Create(OaDefinitionInput input) =>
        Send(service.Save(null, input));

    /// <summary>更新审批流程草稿。</summary>
    [HttpPut("{id:long}"), RequirePermission("oa.definition.manage")]
    public Result<OaDefinition> Update(long id, OaDefinitionInput input) =>
        Send(service.Save(id, input));

    /// <summary>启停审批流程。</summary>
    [HttpPut("{id:long}/status"), RequirePermission("oa.definition.manage")]
    public Result<OaDefinition> SetStatus(long id, OaStatusInput input) =>
        Send(service.SetStatus(id, input));

    /// <summary>发布审批流程并冻结版本。</summary>
    [HttpPost("{id:long}/publish"), RequirePermission("oa.definition.publish")]
    public Result<OaVersion> Publish(long id, OaActionInput input) =>
        Send(service.Publish(id, input));

    /// <summary>查询流程发布历史。</summary>
    [HttpGet("{id:long}/versions"), RequirePermission("oa.definition.view")]
    public Result<Page<OaVersion>> Versions(long id, [FromQuery] Query q) =>
        Send(service.Versions(id, q));

    /// <summary>查看已发布的审批流程与表单。</summary>
    [HttpGet("{id:long}/versions/{number:int}"), RequirePermission("oa.definition.view")]
    public Result<OaVersionDetail> VersionDetail(long id, int number) =>
        Send(service.Version(id, number));

    /// <summary>删除无在途申请的流程。</summary>
    [HttpDelete("{id:long}"), RequirePermission("oa.definition.manage")]
    public Result<bool> Delete(long id, [FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] int? version) =>
        Send(service.Delete(id, version));

    /// <summary>列出当前可发起的审批流程。</summary>
    [HttpGet("available"), RequirePermission("oa.start")]
    public Result<Page<OaVersion>> Available([FromQuery] Query q, string? category) =>
        Send(service.Available(q, category));

    /// <summary>读取发起页表单与自选节点。</summary>
    [HttpGet("{id:long}/start-form"), RequirePermission("oa.start")]
    public Result<OaStartForm> StartForm(long id) =>
        Send(service.StartForm(id));

    /// <summary>读取流程可绑定的表单字段。</summary>
    [HttpGet("forms/{id:long}/fields"), RequirePermission("oa.definition.manage")]
    public Result<JsonElement[]> Fields(long id) =>
        Send(service.Fields(id));

    /// <summary>列出审批条件可用的字典类型。</summary>
    [HttpGet("dictionary-options"), RequirePermission("oa.definition.manage")]
    public Result<OaDictionaryOption[]> DictionaryOptions() =>
        Send(service.DictionaryOptions(RequestLanguage.Resolve(Request)));

    /// <summary>查询审批流程可选人员与设计资源。</summary>
    /// <remarks>仅有 oa.monitor 时可查 APPROVER 和 PROCESS。流程选项包含已发布后停用的流程，指定 status=1 可只查启用流程。</remarks>
    [HttpGet("options"), RequirePermission("oa.definition.manage", "oa.start", "oa.task.view", "oa.delegate.manage", "oa.monitor")]
    public Result<Page<OaOption>> Options([FromQuery] Query q, [FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] string kind) =>
        Send(service.Options(q, kind));

    /// <summary>按冻结版本模拟发起，不写入流程或发送消息。</summary>
    [HttpPost("{id:long}/preview-route"), RequirePermission("oa.start")]
    public Result<OaRouteStep[]> PreviewRoute(long id, OaPreviewInput input) => Send(processes.Preview(id, input));

    /// <summary>导出流程定义 JSON，不含回调、实例及内部游标。</summary>
    [HttpGet("{id:long}/export"), RequirePermission("oa.definition.manage")]
    public Result<OaDefinitionInput> Export(long id) => Send(service.Export(id));

    /// <summary>校验当前租户的引用，将 JSON 导入为独立草稿。</summary>
    [HttpPost("import"), RequirePermission("oa.definition.manage")]
    public Result<OaDefinition> Import(OaDefinitionInput input) => Send(service.Import(input));

    /// <summary>按新编码克隆流程草稿，不复制回调及发布历史。</summary>
    [HttpPost("{id:long}/clone"), RequirePermission("oa.definition.manage")]
    public Result<OaDefinition> Clone(long id, OaCloneInput input) => Send(service.Clone(id, input));

    /// <summary>查询指定流程的签名回调投递日志。</summary>
    [HttpGet("{id:long}/deliveries"), RequirePermission("oa.definition.manage", "oa.monitor")]
    public Result<Page<OaDelivery>> Deliveries(long id, [FromQuery] Query q, long? instanceId, string? state) =>
        Send(service.Deliveries(id, q, instanceId, state));
}
