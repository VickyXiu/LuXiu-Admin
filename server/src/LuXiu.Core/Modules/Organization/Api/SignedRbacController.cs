/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class RbacController
{
    /// <summary>开放接口，账号详情。</summary>
    [HttpGet("/api/v1/open/users/{id:long}"), OpenScope("tenant.employee.detail")]
    public Result<OpenUser> OpenTenantEmployeeDetail(long id)
        { var row = users.Get(id); return Send(new OpenUser(row.Id, row.RealName, row.OrgId, row.Status)); }

    /// <summary>开放接口，新建账号。</summary>
    [HttpPost("/api/v1/open/users"), OpenScope("tenant.employee.create")]
    public Task<Result<User>> OpenTenantEmployeeCreate(UserInput input, CancellationToken ct)
        => AddUser(input, ct);

    /// <summary>开放接口，编辑账号。</summary>
    [HttpPatch("/api/v1/open/users/{id:long}"), OpenScope("tenant.employee.update")]
    public Result<User> OpenTenantEmployeeUpdate(long id, UserInput input)
        => EditUser(id, input);

    /// <summary>开放接口，账号启停状态。</summary>
    [HttpPut("/api/v1/open/users/{id:long}/status"), OpenScope("tenant.employee.status")]
    public Result<OpenUser> OpenTenantEmployeeStatus(long id, SetStatus input)
        {
            var row = users.ChangeStatus(id, input.Status, input.Version);
        return Send(new OpenUser(row.Id, row.RealName, row.OrgId, row.Status));
        }

    /// <summary>开放接口，批量调岗。</summary>
    [HttpPost("/api/v1/open/users/batch-transfer"), OpenScope("tenant.employee.batch-transfer")]
    public Result<MemberResult> OpenTenantEmployeeBatchTransfer(TransferInput input)
        => Transfer(input);

    /// <summary>开放接口，角色列表。</summary>
    [HttpGet("/api/v1/open/roles"), OpenScope("tenant.role.list")]
    public Result<Page<Role>> OpenTenantRoleList([FromQuery] Query query)
        => List(query);

    /// <summary>开放接口，角色详情。</summary>
    [HttpGet("/api/v1/open/roles/{id:long}"), OpenScope("tenant.role.detail")]
    public Result<Role> OpenTenantRoleDetail(long id)
        => RoleDetail(id);

    /// <summary>开放接口，新建角色。</summary>
    [HttpPost("/api/v1/open/roles"), OpenScope("tenant.role.create")]
    public Result<Role> OpenTenantRoleCreate(RoleInput input)
        => AddRole(input);

    /// <summary>开放接口，编辑角色。</summary>
    [HttpPut("/api/v1/open/roles/{id:long}"), OpenScope("tenant.role.update")]
    public Result<Role> OpenTenantRoleUpdate(long id, RoleInput input)
        => EditRole(id, input);

    /// <summary>开放接口，删除角色。</summary>
    [HttpDelete("/api/v1/open/roles/{id:long}"), OpenScope("tenant.role.delete")]
    public Result<bool> OpenTenantRoleDelete(long id)
        => DeleteRole(id);
}
