/// <summary>开放应用接口。</summary>
[Route("api/v1/open-api/apps")]
public sealed class OpenAppsController(OpenApps service, Access access) : Api
{
    /// <summary>分页查询开放应用。</summary>
    [HttpGet, RequirePermission("openapi.view")]
    public Result<Page<OpenApiApp>> List([FromQuery] Query q) => Send(service.List(q));
    /// <summary>查看应用授权与限流设置。</summary>
    [HttpGet("{id:long}"), RequirePermission("openapi.view")]
    public Result<OpenApiApp> Detail(long id) => Send(access.Current.Get<OpenApiApp>(id));
    /// <summary>创建应用并一次性返回密钥。</summary>
    [HttpPost, RequirePermission("openapi.manage")]
    public Result<OpenApiApp> Create(AppInput input) => Send(service.Save(null, input));
    /// <summary>修改应用授权、状态与限流设置。</summary>
    [HttpPut("{id:long}"), RequirePermission("openapi.manage")]
    public Result<OpenApiApp> Update(long id, AppInput input) => Send(service.Save(id, input));
    /// <summary>删除开放应用。</summary>
    [HttpDelete("{id:long}"), RequirePermission("openapi.manage")]
    public Result<bool> Delete(long id)
    {
        access.Current.Remove(access.Current.Get<OpenApiApp>(id));
        return Done();
    }
    /// <summary>轮换并一次性返回新密钥。</summary>
    [HttpPost("{id:long}/rotate-secret"), RequirePermission("openapi.manage")]
    public Result<OpenApiApp> Rotate(long id, [System.ComponentModel.DataAnnotations.Required] int? graceMinutes) => Send(service.Rotate(id, Present(graceMinutes)));
    /// <summary>读取应用各密钥的过期和吊销时间。</summary>
    [HttpGet("{id:long}/keys"), RequirePermission("openapi.view")]
    public Result<List<ApplicationKey>> Keys(long id) => Send(service.Keys(id));
    /// <summary>创建并行密钥，明文只显示一次。</summary>
    [HttpPost("{id:long}/keys"), RequirePermission("openapi.manage")]
    public Result<IssuedKey> Issue(long id, IssueKey input) => Send(service.AddKey(id, input));
    /// <summary>立即吊销应用指定密钥。</summary>
    [HttpPost("{id:long}/keys/{keyId:long}/revoke"), RequirePermission("openapi.manage")]
    public Result<ApplicationKey> Revoke(long id, long keyId) => Send(service.Revoke(id, keyId));
}
