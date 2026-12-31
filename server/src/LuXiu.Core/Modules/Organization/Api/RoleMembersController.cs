/// <summary>角色成员管理与账号解锁。</summary>
[Route("api/v1")]
public sealed class RoleMembersController(RoleMemberService members, UserService users) : Api
{
    /// <summary>查询已授权成员。</summary>
    [HttpGet("roles/{id:long}/users"), RequirePermission("role.view")]
    public Result<Page<User>> Members(long id, [FromQuery] Query q, long? orgId) => Send(members.List(id, q, true, orgId));

    /// <summary>筛选可授权成员。</summary>
    [HttpGet("roles/{id:long}/candidate-users"), RequirePermission("role.manage")]
    public Result<Page<User>> Candidates(long id, [FromQuery] Query q, long? orgId) => Send(members.List(id, q, false, orgId));

    /// <summary>批量授予角色。</summary>
    [HttpPost("roles/{id:long}/users"), RequirePermission("role.manage")]
    public Result<MemberResult> Assign(long id, RoleMemberInput input) => Send(members.Change(id, input, true));

    /// <summary>批量移除角色。</summary>
    [HttpDelete("roles/{id:long}/users"), RequirePermission("role.manage")]
    public Result<MemberResult> Remove(long id, [FromBody] RoleMemberInput input) => Send(members.Change(id, input, false));

    /// <summary>解除数据范围内账号的登录锁定。</summary>
    [HttpPost("users/{id:long}/unlock"), RequirePermission("user.manage", "user.unlock")]
    public Result<bool> Unlock(long id) => Send(users.Unlock(id));
    /// <summary>查询可管理账号的锁定与解锁历史。</summary>
    [HttpGet("users/lock-history"), RequirePermission("user.manage", "user.unlock")]
    public Result<Page<LockHistory>> History([FromQuery] Query query, bool? locked, long? userId) => Send(users.LockHistory(query, locked, userId));
}
