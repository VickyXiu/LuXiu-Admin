namespace LuXiu.Application;

/// <summary>接收人须有相应租户授权。使用请求已解析的可用菜单和启用角色，不接受只凭账号标识的指派。</summary>
public sealed class OaCandidateService
{
    // 控制器构造时 ApiGuard 尚未绑定当前账号，请求只在实际选人时读授权。
    private readonly Func<Store> store;
    private readonly Func<IReadOnlyList<Menu>> menus;
    private Store Db => store();

    /// <summary>使用当前请求的有效菜单和租户。</summary>
    public OaCandidateService(Access access)
    {
        store = () => access.Current;
        menus = () => access.Available;
    }

    internal OaCandidateService(Store current, IReadOnlyList<Menu> available)
    {
        store = () => current;
        menus = () => available;
    }

    private readonly Dictionary<string, long[]> grants = [];

    internal ISugarQueryable<User> Users(bool copy)
    {
        string permission = copy ? "oa.cc.view" : "oa.task.approve";
        var menuIds = menus().Where(m => m.PermissionCode == permission && (Db.Owner == Store.System || m.BuiltIn))
            .Select(m => m.Id).ToArray();
        var query = Db.Rows<User>().Where(u => u.Status == 1);
        if (menuIds.Length == 0) return query.Where(u => false);
        if (!grants.TryGetValue(permission, out var roles))
        {
            var ids = Db.Rows<RoleMenu>().Where(m => menuIds.Contains(m.MenuId)).Select(m => m.RoleId).ToList();
            roles = grants[permission] = Db.Rows<Role>().Where(r => r.Status == 1 && ids.Contains(r.Id)).Select(r => r.Id).ToArray();
        }
        if (roles.Length == 0) return query.Where(u => u.AccountType == 888 || u.AccountType == 999);
        var tenant = Db.Owner;
        return query.Where(u => u.AccountType == 888 || u.AccountType == 999 ||
            SqlFunc.Subqueryable<UserRole>().Where(r => r.TenantId == tenant && !r.IsDeleted &&
                r.UserId == u.Id && roles.Contains(r.RoleId)).Any());
    }

    internal User[] Filter(long[] ids, bool copy)
    {
        if (ids.Length == 0) return [];
        var rows = Users(copy).Where(u => ids.Contains(u.Id)).Select(u => new User
            { Id = u.Id, RealName = u.RealName }).ToList().ToDictionary(u => u.Id);
        return ids.Distinct().Where(rows.ContainsKey).Select(id => rows[id]).ToArray();
    }

    internal User One(long id) => Filter([id], false).SingleOrDefault() ?? throw OaFlowService.AssigneeError();
}
