/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class TenantsController
{
    /// <summary>开放接口，租户列表。</summary>
    [HttpGet("/api/v1/open/platform/tenants"), OpenScope("platform.tenant.list")]
    public Result<Page<Tenant>> OpenPlatformTenantList([FromQuery] Query query, string? expiryBucket)
        => List(query, expiryBucket);

    /// <summary>开放接口，租户详情。</summary>
    [HttpGet("/api/v1/open/platform/tenants/{id:long}"), OpenScope("platform.tenant.detail")]
    public Result<Tenant> OpenPlatformTenantDetail(long id)
        => Detail(id);

    /// <summary>开放接口，开通租户。</summary>
    [HttpPost("/api/v1/open/platform/tenants"), OpenScope("platform.tenant.create")]
    public Result<Tenant> OpenPlatformTenantCreate(TenantInput input)
        => Create(input);

    /// <summary>开放接口，更新租户。</summary>
    [HttpPatch("/api/v1/open/platform/tenants/{id:long}"), OpenScope("platform.tenant.update")]
    public Result<Tenant> OpenPlatformTenantUpdate(long id, TenantInput input)
        => Update(id, input);

    /// <summary>开放接口，租户状态。</summary>
    [HttpPut("/api/v1/open/platform/tenants/{id:long}/status"), OpenScope("platform.tenant.status")]
    public Result<Tenant> OpenPlatformTenantStatus(long id, SetStatus input)
        => SetStatus(id, input);
}
