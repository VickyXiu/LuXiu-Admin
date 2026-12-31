using MapsterMapper;

namespace LuXiu.Core;

/// <summary>角色、菜单授权和数据范围管理。</summary>
public sealed class RoleService(Access access, IMapper mapper)
{
    private Store Current => access.Current;

    /// <summary>获取角色及其授权信息。</summary>
    public Role Get(long id)
    {
        var role = Current.Get<Role>(id);
        role.MenuIds = Current.Rows<RoleMenu>().Where(x => x.RoleId == id).Select(x => x.MenuId).ToArray();
        role.CustomOrgIds = Current.Rows<RoleOrg>().Where(x => x.RoleId == id).Select(x => x.OrgId).ToArray();
        var codes = access.Grantable.ToDictionary(m => m.Id, m => m.PermissionCode);
        role.PermissionScopes = Current.Rows<RoleMenu>().Where(x => x.RoleId == id && x.DataScope != null).ToList()
            .Where(x => codes.ContainsKey(x.MenuId)).Select(x => new PermissionScope(codes[x.MenuId], x.DataScope!.Value, x.OrgIds)).ToArray();
        return role;
    }

    // An operator may delegate only permissions and departments within their own authority.
    private void Validate(long[] menus, int dataScope, long[] orgs, string action)
    {
        OrganizationRules.CheckGrant(menus, dataScope, orgs, access.Grantable, access.IsSystem,
            access.Admin, access.Granted, access.VisibleOrgs(action));
        if (orgs.Length > 0 && Current.Rows<Organization>().Count(o => orgs.Contains(o.Id) && o.Status == 1) != orgs.Length)
            throw new Fault(ErrorCodes.RoleOrgInvalid);
    }

    /// <summary>判断能否分配指定角色。</summary>
    public void CanAssign(long id, string action = "role.manage")
    {
        var role = Get(id);
        if (role.Status != 1) throw new Fault(ErrorCodes.RoleDisabled);
        ValidateRole(role, action);
    }

    internal Role Editable(long id)
    {
        var role = Get(id);
        if (!access.Admin)
        {
            if (access.Roles.Any(x => x.Id == id)) throw new Fault(ErrorCodes.RoleSelfEditForbidden);
            ValidateRole(role);
        }
        return role;
    }

    /// <summary>保存角色和授权关系。</summary>
    public Role Save(long? id, RoleInput input)
    {
        var role = id == null ? new Role() : Editable(id.Value);
        var menus = (input.MenuIds ?? role.MenuIds).ToHashSet();
        foreach (var code in input.PermissionCodes ?? [])
        {
            if (string.IsNullOrWhiteSpace(code)) throw new Fault(ErrorCodes.RolePermissionEmpty);
            var nodes = access.Grantable.Where(x => x.PermissionCode == code).ToArray();
            if (nodes.Length == 0) throw new Fault(ErrorCodes.RoleGrantForbidden);
            menus.UnionWith(nodes.Select(n => n.Id));
        }
        role.MenuIds = menus.ToArray();
        role.CustomOrgIds = Present(input.DataScope) == 5 ? (input.CustomOrgIds ?? role.CustomOrgIds).Distinct().ToArray() : [];
        var selected = access.Grantable.Where(x => menus.Contains(x.Id)).Select(x => x.PermissionCode).ToHashSet();
        role.PermissionScopes = input.PermissionScopes ?? role.PermissionScopes.Where(x => selected.Contains(x.PermissionCode)).ToArray();
        if (role.PermissionScopes.Any(x => x == null || string.IsNullOrWhiteSpace(x.PermissionCode) || !selected.Contains(x.PermissionCode)) ||
            role.PermissionScopes.GroupBy(x => x.PermissionCode).Any(g => g.Count() > 1)) throw new Fault(ErrorCodes.RoleGrantForbidden);
        role.Code = Key(input.Code);
        role.Name = Required(input.Name, 100);
        role.DataScope = Present(input.DataScope);
        ValidateRole(role);
        role.Status = Status(input.Status);
        role.SortNo = Present(input.SortNo);
        role.Remark = Optional(input.Remark, 500);
        return Current.Atomic(() =>
        {
            if (id == null) Current.Add(role);
            else
            {
                Current.Save(role, input.Version);
                Clear(role.Id);
            }
            foreach (var menu in role.MenuIds)
            {
                var code = access.Grantable.Single(x => x.Id == menu).PermissionCode;
                var scope = role.PermissionScopes.SingleOrDefault(x => x.PermissionCode == code);
                Current.Add(new RoleMenu { RoleId = role.Id, MenuId = menu, DataScope = scope?.DataScope,
                    OrgIds = scope?.DataScope == 5 ? scope.CustomOrgIds : null });
            }
            foreach (var org in role.CustomOrgIds) Current.Add(new RoleOrg { RoleId = role.Id, OrgId = org });
            return role;
        });
    }

    private void Clear(long roleId)
    {
        var tenant = Current.TenantId;
        Current.Db.Deleteable<RoleMenu>().Where(x => x.RoleId == roleId && x.TenantId == tenant).ExecuteCommand();
        Current.Db.Deleteable<RoleOrg>().Where(x => x.RoleId == roleId && x.TenantId == tenant).ExecuteCommand();
    }

    /// <summary>删除角色。</summary>
    public void Delete(long id)
    {
        var role = Get(id);
        if (Current.Rows<UserRole>().Any(x => x.RoleId == id)) throw new Fault(ErrorCodes.RoleInUse);
        if (!access.Admin) ValidateRole(role);
        Current.Atomic(() =>
        {
            Clear(id);
            role.Code = "deleted-" + role.Id;
            Current.Remove(role);
            return true;
        });
    }

    private void ValidateRole(Role role, string action = "role.manage")
    {
        Validate(role.MenuIds, role.DataScope, role.CustomOrgIds, action);
        foreach (var entry in role.PermissionScopes)
            Validate([], entry.DataScope, entry.CustomOrgIds ?? [], action);
        if (access.Admin) return;
        foreach (var node in access.Grantable.Where(m => role.MenuIds.Contains(m.Id) && m.PermissionCode.Length != 0))
        {
            var entry = role.PermissionScopes.FirstOrDefault(x => x.PermissionCode == node.PermissionCode);
            var scope = entry?.DataScope ?? role.DataScope;
            var range = access.VisibleOrgs(node.PermissionCode);
            if (range == null) continue;
            if (scope is 1 or 2 or 3 || (scope == 5 && (entry?.CustomOrgIds ?? role.CustomOrgIds).Any(x => !range.Contains(x))) ||
                scope == 4 && !access.IncludesSelf(node.PermissionCode) && !range.Contains(access.User.OrgId))
                throw new Fault(ErrorCodes.RoleScopeForbidden);
        }
    }

    internal Option[] Options() => Current.Rows<Role>().Where(r => r.Status == 1).OrderBy(r => r.SortNo)
        .ToList().Select(mapper.Map<Role, Option>).ToArray();

    internal Role SetStatus(long id, StatusChange input)
    {
        var row = Editable(id);
        row.Status = Status(input.Status);
        return Current.Save(row, input.Version);
    }

    /// <summary>检查主库中的角色授权关系，包含所有共享库企业。</summary>
    public static bool UsesMenu(Store main, long id) =>
        main.Rows<RoleMenu>().ClearFilter<ITenantIdFilter>().Any(x => x.MenuId == id);

    /// <summary>在指定企业内统计菜单变动影响的角色及账号数。</summary>
    public static (int Roles, int Users) GrantImpact(Store store, long[] changed)
    {
        var roles = store.Rows<RoleMenu>().Where(m => changed.Contains(m.MenuId)).Select(m => m.RoleId).ToList().Distinct().ToArray();
        var users = store.Rows<UserRole>().Where(m => roles.Contains(m.RoleId)).Select(m => m.UserId).ToList().Distinct().Count();
        return (roles.Length, users);
    }
}
