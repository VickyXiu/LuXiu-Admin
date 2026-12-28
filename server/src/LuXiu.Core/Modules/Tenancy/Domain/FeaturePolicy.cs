namespace LuXiu.Core;

/// <summary>企业功能上界与菜单层级校验。</summary>
public static class FeaturePolicy
{
    /// <summary>校验作用域并补齐选中项的上级，公共节点始终保留。</summary>
    public static long[] Normalize(IEnumerable<long> ids, IEnumerable<Menu> available)
    {
        var lookup = available.ToDictionary(m => m.Id);
        var result = new HashSet<long>();
        foreach (var id in ids)
        {
            if (!lookup.ContainsKey(id)) throw new Fault(ErrorCodes.RoleGrantForbidden);
            var key = id;
            while (key != 0 && result.Add(key)) key = lookup[key].ParentId;
        }
        return result.Order().ToArray();
    }

    /// <summary>排除未授权功能和父级不可用的节点。</summary>
    public static List<Menu> Limit(List<Menu> available, TenantFeatureGrant? grant)
    {
        var ids = grant?.GrantedMenuIds.ToHashSet() ?? [];
        // 基础页面仍需无权限的导航分组，不能因此放开同组其他功能。
        var basicParents = available.Where(m => m.Code is "home" or "account" or "messages")
            .Select(m => m.ParentId).ToHashSet();
        var included = new HashSet<long> { 0 };
        return available.Where(m => included.Contains(m.ParentId) &&
            (m.Code is "home" or "account" or "messages" || ids.Contains(m.Id) ||
             m.MenuType == "GROUP" && m.PermissionCode.Length == 0 && basicParents.Contains(m.Id)) && included.Add(m.Id)).ToList();
    }
}
