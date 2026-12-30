/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class TenantPackagesController
{
    /// <summary>开放接口，租户授权。</summary>
    [HttpGet("/api/v1/open/tenants/{id:long}/grants"), OpenScope("system.tenant.grants.read")]
    public Result<TenantFeatureGrant> OpenSystemTenantGrantsRead(long id)
        => Current(id);

    /// <summary>开放接口，修改租户授权。</summary>
    [HttpPut("/api/v1/open/tenants/{id:long}/grants"), OpenScope("system.tenant.grants.write")]
    public Result<TenantFeatureGrant> OpenSystemTenantGrantsWrite(long id, FeatureInput input)
        => UpdateFeatures(id, input);

    /// <summary>开放接口，租户授权历史。</summary>
    [HttpGet("/api/v1/open/tenants/{id:long}/grant-changes"), OpenScope("system.tenant.grants.history")]
    public Result<Page<TenantFeatureGrantHistory>> OpenSystemTenantGrantsHistory(long id, [FromQuery] Query query)
        => History(id, query);
}
