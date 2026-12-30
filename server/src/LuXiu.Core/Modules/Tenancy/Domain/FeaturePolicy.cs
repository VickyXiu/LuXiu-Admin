namespace LuXiu.Core;

/// <summary>企业功能上界与菜单层级校验。</summary>
public static class FeaturePolicy
{
    /// <summary>校验企业可授权范围，只补齐所选节点的上级，空集合保持为空。</summary>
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
        var included = new HashSet<long> { 0 };
        return available.Where(m => ids.Contains(m.Id) && included.Contains(m.ParentId) && included.Add(m.Id)).ToList();
    }
}
