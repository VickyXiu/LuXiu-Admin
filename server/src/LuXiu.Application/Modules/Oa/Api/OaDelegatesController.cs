/// <summary>离岗审批代理接口。</summary>
[Route("api/v1/oa/delegates")]
public sealed class OaDelegatesController(OaDelegateService service) : Api
{
    /// <summary>查询我的离岗代理。</summary>
    [HttpGet, RequirePermission("oa.delegate.manage")]
    public Result<Page<OaDelegate>> List([FromQuery] Query q) =>
        Send(service.List(q));

    /// <summary>创建离岗代理。</summary>
    [HttpPost, RequirePermission("oa.delegate.manage")]
    public Result<OaDelegate> Create(OaDelegateInput input) =>
        Send(service.Save(null, input));

    /// <summary>调整离岗代理。</summary>
    [HttpPut("{id:long}"), RequirePermission("oa.delegate.manage")]
    public Result<OaDelegate> Update(long id, OaDelegateInput input) =>
        Send(service.Save(id, input));

    /// <summary>删除离岗代理。</summary>
    [HttpDelete("{id:long}"), RequirePermission("oa.delegate.manage")]
    public Result<bool> Delete(long id, [FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] int? version) =>
        Send(service.Delete(id, version));
}
