namespace LuXiu.Core;

/// <summary>从角色侧按操作者的数据范围管理成员。</summary>
public sealed class RoleMemberService(Access access, UserService users, RoleService roles)
{
    private Store Store => access.Current;

    /// <summary>分页查询已分配成员或可分配的普通员工。</summary>
    public Page<User> List(long id, Query q, bool assigned, long? orgId)
    {
        if (assigned) roles.Get(id);
        else roles.CanAssign(id);
        var ids = Store.Rows<UserRole>().Where(x => x.RoleId == id).Select(x => x.UserId).ToList();
        var rows = users.Visible(assigned ? "role.view" : "role.manage").WhereIF(orgId > 0, u => u.OrgId == orgId)
            .WhereIF(q.Status.HasValue, u => u.Status == q.Status)
            .WhereIF(q.Text != "", u => u.Account.Contains(q.Text) || u.RealName.Contains(q.Text) || u.Email.Contains(q.Text));
        if (assigned) rows = rows.Where(u => ids.Contains(u.Id));
        else rows = rows.Where(u => !ids.Contains(u.Id) && u.Id != access.User.Id && u.Status == 1 && u.AccountType == 777);
        var page = q.Read(rows);
        users.Present(page.Items);
        return page;
    }

    /// <summary>整批校验并按员工版本更新，忽略没有实际变化的成员。</summary>
    public MemberResult Change(long id, RoleMemberInput input, bool add) => Store.Atomic(() =>
    {
        if (input.UserIds.Length is 0 or > 100) throw new Fault(ErrorCodes.MembersInvalid);
        roles.CanAssign(id);
        var count = 0;
        foreach (var uid in input.UserIds.Distinct().Order())
        {
            var user = users.Get(uid, "role.manage");
            if (user.Id == access.User.Id || user.AccountType != 777 || add && user.Status != 1) throw Fault.Denied();
            var targets = user.RoleIds.ToHashSet();
            if (!(add ? targets.Add(id) : targets.Remove(id))) continue;
            users.Assign(uid, new RoleAssignment(targets.ToArray(), user.Version), "role.manage");
            count++;
        }
        return new MemberResult(count);
    });
}
