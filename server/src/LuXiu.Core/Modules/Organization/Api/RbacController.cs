/// <summary>角色与账号授权接口。</summary>
[Route("api/v1")]
public sealed partial class RbacController(Access access, Roles roles, Users users, ManagementLists lists, Parameters parameters, AccountLinks links) : Api
{
    /// <summary>选择当前数据范围内启用的组织负责人。</summary>
    [HttpGet("users/options"), RequirePermission("dept.manage", "user.view")]
    public Result<LeaderOption[]> LeaderOptions([FromServices] Organizations orgs)
    {
        var action = access.Permissions.Contains("dept.manage") ? "dept.manage" : "user.view";
        var rows = orgs.Leaders(action).OrderBy(u => u.RealName).ToList();
        var ids = rows.Select(u => u.OrgId).Distinct().ToList();
        var names = access.Current.Rows<Organization>().Where(o => ids.Contains(o.Id)).ToList().ToDictionary(o => o.Id, o => o.Name);
        return Send(rows.Select(u => new LeaderOption(u.Id, u.RealName, u.Account, names.GetValueOrDefault(u.OrgId, ""))).ToArray());
    }

    /// <summary>分页查询角色。</summary>
    [HttpGet("roles"), RequirePermission("role.view", "role.manage")]
    public Result<Page<Role>> List([FromQuery] Query q)
        => Send(lists.RoleRows(q));

    /// <summary>列出可选角色。</summary>
    [HttpGet("roles/options"), RequirePermission("role.view", "role.manage", "user.view", "user.manage", "user.assign", "user.reset_password", "user.unlock")]
    public Result<Option[]> Options() => Send(access.Current.Rows<Role>().Where(r => r.Status == 1).OrderBy(r => r.SortNo)
        .ToList().Select(r => new Option(r.Id, r.Code, r.Name)).ToArray());

    /// <summary>查看角色的菜单与数据范围。</summary>
    [HttpGet("roles/{id:long}"), RequirePermission("role.view", "role.manage")]
    public Result<Role> RoleDetail(long id) => Send(roles.Get(id));
    /// <summary>新增角色并配置权限。</summary>
    [HttpPost("roles"), RequirePermission("role.manage")]
    public Result<Role> AddRole(RoleInput input) => Send(roles.Save(null, input));
    /// <summary>修改角色及授权范围。</summary>
    [HttpPut("roles/{id:long}"), RequirePermission("role.manage")]
    public Result<Role> EditRole(long id, RoleInput input) => Send(roles.Save(id, input));

    /// <summary>启用或停用角色，保留现有授权关系。</summary>
    [HttpPut("roles/{id:long}/status"), RequirePermission("role.manage")]
    public Result<Role> RoleStatus(long id, StatusChange input)
    {
        var row = roles.Editable(id);
        row.Status = Status(input.Status);
        return Send(access.Current.Save(row, input.Version));
    }
    /// <summary>删除角色。</summary>
    [HttpDelete("roles/{id:long}"), RequirePermission("role.manage")]
    public Result<bool> DeleteRole(long id)
    {
        roles.Delete(id);
        return Done();
    }

    /// <summary>分页查询数据范围内的账号。</summary>
    [HttpGet("users"), RequirePermission("user.view", "user.manage", "user.assign", "user.reset_password", "user.unlock")]
    public Result<Page<User>> Employees([FromQuery] Query q, long? orgId, long? posId, long? roleId, string? employeeStatus)
        => Send(lists.UserRows(q, orgId, posId, roleId, employeeStatus));

    /// <summary>查看账号及其角色。</summary>
    [HttpGet("users/{id:long}"), RequirePermission("user.view", "user.manage", "user.assign", "user.reset_password", "user.unlock")]
    public Result<User> Detail(long id) => Send(users.Get(id));
    /// <summary>创建账号。</summary>
    [HttpPost("users"), RequirePermission("user.manage")]
    public async Task<Result<User>> AddUser(UserInput input, CancellationToken ct)
    {
        var user = users.Save(null, input);
        if (user.InitialPassword != null)
        {
            user.Delivery = await Deliver(user, ct);
            if (user.Delivery != "MANUAL") user.InitialPassword = null;
        }
        return Send(user);
    }
    private async Task<string> Deliver(User user, CancellationToken ct)
    {
        if (access.Platform || user.Email.Length == 0 || parameters.Policy("auth.credential_delivery") != "EMAIL") return "MANUAL";
        try
        {
            await links.Send(access.Current, user, user.Email, true, English, ct, temporary: true);
            return "EMAIL_PENDING";
        }
        catch (Fault fault) when (fault.Code == ErrorCodes.MailUnavailable) { return "EMAIL_FAILED"; }
    }
    /// <summary>编辑账号资料。</summary>
    [HttpPut("users/{id:long}"), RequirePermission("user.manage")]
    public Result<User> EditUser(long id, UserInput input) => Send(users.Save(id, input));

    /// <summary>启用或停用账号，停用时立即撤销该账号的会话。</summary>
    [HttpPut("users/{id:long}/status"), RequirePermission("user.manage")]
    public Result<User> UserStatus(long id, StatusChange input)
    {
        var row = users.ChangeStatus(id, input.Status, input.Version);
        users.Present([row], true);
        return Send(row);
    }
    /// <summary>更新账号的角色分配。</summary>
    [HttpPut("users/{id:long}/roles"), RequirePermission("user.manage", "user.assign")]
    public Result<User> Assign(long id, RoleAssignment input) => Send(users.Assign(id, input, access.UserAction("user.assign")));
    /// <summary>重置账号密码。</summary>
    [HttpPost("users/{id:long}/reset-password"), RequirePermission("user.manage", "user.reset_password")]
    public async Task<Result<Temporary>> Reset(long id, ResetInput? input, CancellationToken ct)
    {
        var result = users.Reset(id, input);
        if (result.TemporaryPassword == null) return Send(result);
        var saved = access.Current.Get<User>(id);
        var delivery = saved.EmailVerified ? await Deliver(saved, ct) : "MANUAL";
        return Send(new Temporary(delivery == "MANUAL" ? result.TemporaryPassword : null) { Delivery = delivery });
    }
    /// <summary>删除账号。</summary>
    [HttpDelete("users/{id:long}"), RequirePermission("user.manage")]
    public Result<bool> DeleteUser(long id)
    {
        users.Delete(id);
        return Done();
    }

    /// <summary>批量调岗。</summary>
    [HttpPost("users/transfer"), RequirePermission("user.manage")]
    public Result<MemberResult> Transfer(TransferInput input) => Send(new MemberResult(users.Move(input)));
}
