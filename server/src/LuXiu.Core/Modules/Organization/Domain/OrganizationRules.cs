namespace LuXiu.Core;

/// <summary>组织层级和角色可授权边界。</summary>
public static class OrganizationRules
{
    /// <summary>集团只能位于顶层或隶属于集团，其他类型不限制层级。</summary>
    public static void CheckChildType(string parentType, string childType)
    {
        if (childType == "101" && parentType != "101") throw new Fault(ErrorCodes.OrgTypeInvalid);
    }

    /// <summary>拒绝向普通租户开放平台节点及平台权限码。</summary>
    public static bool InScope(Menu menu, bool platform) =>
        (menu.Scope == "COMMON" || platform && menu.Scope == "PLATFORM") &&
        (platform || !menu.PermissionCode.StartsWith("platform.", StringComparison.OrdinalIgnoreCase));

    /// <summary>检查上级链是否缺失或包含环。</summary>
    public static void CheckParent(long id, long parentId, IReadOnlyDictionary<long, long> parents)
    {
        var visited = new HashSet<long> { id };
        for (var p = parentId; p != 0; p = parents[p])
            if (!visited.Add(p) || !parents.ContainsKey(p)) throw new Fault(ErrorCodes.OrgParentCycle);
    }

    /// <summary>限制授权菜单和自定义部门不得超出操作者的数据范围。</summary>
    public static void CheckGrant(long[] menus, int dataScope, long[] orgs, IEnumerable<Menu> available,
        bool platform, bool admin, IReadOnlySet<long> granted, IReadOnlySet<long>? scope)
    {
        if (dataScope is < 1 or > 5) throw new Fault(ErrorCodes.RoleScopeInvalid, ("min", 1), ("max", 5));
        if (dataScope == 5 && orgs.Length == 0) throw new Fault(ErrorCodes.RoleCustomOrgsRequired);
        var allowed = available.Where(m => InScope(m, platform) && (admin || granted.Contains(m.Id))).Select(m => m.Id).ToHashSet();
        if (menus.Any(m => !allowed.Contains(m))) throw new Fault(ErrorCodes.RoleGrantForbidden);
        if (scope != null && (dataScope is 1 or 2 or 3 || orgs.Any(o => !scope.Contains(o)))) throw new Fault(ErrorCodes.RoleScopeForbidden);
    }
}
