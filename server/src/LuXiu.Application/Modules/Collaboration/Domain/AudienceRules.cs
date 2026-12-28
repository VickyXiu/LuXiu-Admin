namespace LuXiu.Application;

/// <summary>公告受众标识和成员匹配规则。</summary>
public static class AudienceRules
{
    /// <summary>校验、去重并排序指定受众标识。</summary>
    public static long[] Normalize(string[]? input)
    {
        var ids = (input ?? []).Select(s => long.TryParse(s, out long id) ? id : 0).Distinct().Order().ToArray();
        if (ids.Length is 0 or > 2000 || ids[0] <= 0) throw new Fault(ErrorCodes.NoticeAudienceInvalid);
        return ids;
    }

    /// <summary>匹配全部、个人、部门或角色受众。</summary>
    public static bool Includes(string kind, IReadOnlySet<long> ids, long userId, long orgId, bool inRole) => kind switch
    {
        "ALL" => true, "USER" => ids.Contains(userId), "ORG" => ids.Contains(orgId),
        "ROLE" => inRole, _ => false
    };
}
