/// <summary>角色成员管理与账号解锁。</summary>
[Route("api/v1")]
public sealed class RoleMembersController(RoleMembers members, Access access, Users users) : Api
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
    public Result<bool> Unlock(long id)
    {
        var user = users.Get(id, access.UserAction("user.unlock"));
        if (user.AccountType != 777 && !access.Admin) throw Fault.Denied();
        AccountLocks.Reset(access.Current, user.Id);
        return Done();
    }
    /// <summary>查询可管理账号的锁定与解锁历史。</summary>
    [HttpGet("users/lock-history"), RequirePermission("user.manage", "user.unlock")]
    public Result<Page<LockHistory>> History([FromQuery] Query query, bool? locked, long? userId)
    {
        var ids = users.Visible(access.UserAction("user.unlock")).Select(x => x.Id).ToList();
        var now = DateTime.UtcNow;
        var key = query.Text;
        query.SortOrder ??= "desc";
        return Send(query.Read(access.Current.Rows<LockHistory>().Where(h => ids.Contains(h.UserId))
            .WhereIF(key != "", h => h.Account.Contains(key)).WhereIF(userId.HasValue, h => h.UserId == userId)
            .WhereIF(locked == true, h => h.UnlockedAt == null && h.LockedUntil > now)
            .WhereIF(locked == false, h => h.UnlockedAt != null || h.LockedUntil <= now)));
    }
}
