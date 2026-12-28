/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class OrganizationsController
{
    /// <summary>开放接口，新建组织。</summary>
    [HttpPost("/api/v1/open/orgs"), OpenScope("tenant.department.create")]
    public Result<Organization> OpenTenantDepartmentCreate(OrgInput input)
        => AddOrg(input);

    /// <summary>开放接口，编辑组织。</summary>
    [HttpPatch("/api/v1/open/orgs/{id:long}"), OpenScope("tenant.department.update")]
    public Result<Organization> OpenTenantDepartmentUpdate(long id, OrgInput input)
        => EditOrg(id, input);

    /// <summary>开放接口，组织状态。</summary>
    [HttpPut("/api/v1/open/orgs/{id:long}/status"), OpenScope("tenant.department.status")]
    public Result<Organization> OpenTenantDepartmentStatus(long id, SetStatus input)
            => Send(orgs.ChangeStatus(id, input.Status, input.Version));

    /// <summary>开放接口，合并组织。</summary>
    [HttpPost("/api/v1/open/orgs/{id:long}/merge"), OpenScope("tenant.department.merge")]
    public Result<MemberResult> OpenTenantDepartmentMerge(long id, MergeInput input)
        => Merge(id, input);

    /// <summary>开放接口，删除组织。</summary>
    [HttpDelete("/api/v1/open/orgs/{id:long}"), OpenScope("tenant.department.delete")]
    public Result<bool> OpenTenantDepartmentDelete(long id)
        => DeleteOrg(id);

    /// <summary>开放接口，岗位列表。</summary>
    [HttpGet("/api/v1/open/positions"), OpenScope("positions.read")]
    public Result<Page<Position>> OpenPositionsRead([FromQuery] Query query)
        => Positions(query);
}
