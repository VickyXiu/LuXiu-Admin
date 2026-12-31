namespace LuXiu.Application;

/// <summary>公告受众与审批人解析。</summary>
public sealed class NoticeAudienceService(Store store, bool children = false)
{
    private sealed record Member(long Id, string RealName, long OrgId, int AccountType);
    private List<Member>? members;
    private List<Member> Members => members ??= store.Rows<User>().Where(u => u.Status == 1)
        .Select(u => new { u.Id, u.RealName, u.OrgId, u.AccountType }).ToList()
        .Select(u => new Member(u.Id, u.RealName, u.OrgId, u.AccountType)).ToList();

    /// <summary>获取可选部门、角色与用户。</summary>
    public AudienceOptions Options()
    {
        var orgs = store.Rows<Organization>().Where(o => o.Status == 1).OrderBy(o => o.SortNo).ToList();
        var names = orgs.ToDictionary(o => o.Id, o => o.Name);
        return new(orgs.Select(o => new AudienceOrg(o.Id, o.ParentId, o.Name)).ToList(),
            store.Rows<Role>().Where(r => r.Status == 1).OrderBy(r => r.SortNo).ToList().Select(r => new Option(r.Id, r.Code, r.Name)).ToList(),
            Members.Select(u => new AudienceUser(u.Id, u.RealName, names.GetValueOrDefault(u.OrgId, ""))).ToList());
    }

    /// <summary>校验受众类型和标识。</summary>
    public string[] Validate(string kind, string[]? input)
    {
        if (kind == "ALL") return [];
        var ids = AudienceRules.Normalize(input);
        var count = kind switch
        {
            "USER" => store.Rows<User>().Count(u => u.Status == 1 && ids.Contains(u.Id)),
            "ORG" => store.Rows<Organization>().Count(o => o.Status == 1 && ids.Contains(o.Id)),
            "ROLE" => store.Rows<Role>().Count(r => r.Status == 1 && ids.Contains(r.Id)),
            _ => 0
        };
        if (count != ids.Length) throw new Fault(ErrorCodes.NoticeAudienceInvalid);
        return ids.Select(i => i.ToString()).ToArray();
    }

    private HashSet<long> UsersInRoles(long[] roles)
    {
        var enabled = store.Rows<Role>().Where(r => r.Status == 1 && roles.Contains(r.Id)).Select(r => r.Id).ToList();
        return store.Rows<UserRole>().Where(r => enabled.Contains(r.RoleId)).Select(r => r.UserId).ToList().ToHashSet();
    }

    /// <summary>查找具备指定权限的处理人。</summary>
    public long[] Handlers(IEnumerable<Menu> menus, string permission, Notice notice)
    {
        var codes = menus.Where(m => m.PermissionCode == permission || m.PermissionCode == "notice.view")
            .ToDictionary(m => m.Id, m => m.PermissionCode);
        if (!codes.ContainsValue(permission)) return [];
        var roles = store.Rows<Role>().Where(r => r.Status == 1).ToList().ToDictionary(r => r.Id);
        var grants = store.Rows<RoleMenu>().ToList().Where(m => roles.ContainsKey(m.RoleId) && codes.ContainsKey(m.MenuId)).ToLookup(m => m.RoleId);
        var assigned = store.Rows<UserRole>().ToList().ToLookup(m => m.UserId);
        var custom = store.Rows<RoleOrg>().ToList().ToLookup(x => x.RoleId, x => x.OrgId);
        var parents = store.Rows<Organization>().ToList().ToDictionary(x => x.Id, x => x.ParentId);
        var owner = notice.OrgId;
        var ancestors = new HashSet<long>();
        for (var id = owner; id != 0 && ancestors.Add(id); id = parents.GetValueOrDefault(id)) { }
        bool Can(Member user, string code) => assigned[user.Id].SelectMany(x => grants[x.RoleId])
            .Where(m => codes[m.MenuId] == code).Any(m => (m.DataScope ?? roles[m.RoleId].DataScope) switch
            {
                1 => true, 2 => ancestors.Contains(user.OrgId), 3 => owner > 0 && user.OrgId == owner,
                4 => user.Id == notice.CreatedBy,
                5 => m.DataScope.HasValue ? m.OrgIds?.Contains(owner) == true : custom[m.RoleId].Contains(owner),
                _ => false
            });
        return Members.Where(m => m.AccountType == 888 || Can(m, "notice.view") && Can(m, permission)).Select(m => m.Id).ToArray();
    }

    /// <summary>计算公告实际接收人。</summary>
    public long[] Recipients(Notice notice, bool allowEmpty = false)
    {
        Validate(notice.AudienceType, notice.AudienceIds);
        var recipients = Current(notice);
        return !allowEmpty && recipients.Length == 0 ? throw new Fault(ErrorCodes.NoticeAudienceEmpty) : recipients;
    }

    /// <summary>按当前启用成员或冻结名单去重，允许已发布公告的受众变为空。</summary>
    public long[] Current(Notice notice)
    {
        if (notice.RecipientSnapshot != null)
        {
            var frozen = notice.RecipientSnapshot.ToHashSet();
            return Members.Where(m => frozen.Contains(m.Id)).Select(m => m.Id).ToArray();
        }
        var ids = notice.AudienceIds.Select(long.Parse).ToArray();
        var roles = notice.AudienceType == "ROLE" ? UsersInRoles(ids) : [];
        var targets = ids.ToHashSet();
        if (children && notice.AudienceType == "ORG")
        {
            var tree = store.Rows<Organization>().Where(x => x.Status == 1).ToList().ToLookup(x => x.ParentId);
            var queue = new Queue<long>(ids);
            while (queue.TryDequeue(out var parent))
                foreach (var child in tree[parent]) if (targets.Add(child.Id)) queue.Enqueue(child.Id);
        }
        var departments = targets.ToList();
        HashSet<long> extra = notice.AudienceType == "ORG"
            ? store.Rows<UserOrganization>().Where(x => departments.Contains(x.OrgId)).Select(x => x.UserId).ToList().ToHashSet()
            : [];
        var audience = Members.Where(u => extra.Contains(u.Id) || AudienceRules.Includes(notice.AudienceType, targets, u.Id, u.OrgId,
            roles.Contains(u.Id))).Select(u => u.Id).ToArray();
        return audience;
    }

    // Re-evaluate membership for every request, even for users whose admin rights bypass role authorization.
    /// <summary>构造用户的公告阅读权限判断。</summary>
    public Func<Notice, bool> Reader(User user)
    {
        if (user.TenantId != store.TenantId) return _ => false;
        var membership = store.Rows<UserOrganization>().Where(x => x.UserId == user.Id).Select(x => x.OrgId).ToList();
        membership.Add(user.OrgId);
        var assigned = store.Rows<UserRole>().Where(r => r.UserId == user.Id).Select(r => r.RoleId).ToList();
        var roles = store.Rows<Role>().Where(r => assigned.Contains(r.Id) && r.Status == 1).Select(r => r.Id)
            .ToList().Select(id => id.ToString()).ToHashSet();
        var orgs = new HashSet<string>();
        var tree = store.Rows<Organization>().Where(o => o.Status == 1).ToList().ToDictionary(x => x.Id, x => x.ParentId);
        foreach (var orgId in membership)
        {
            for (var id = orgId; tree.TryGetValue(id, out var parent) && orgs.Add(id.ToString()); id = parent)
                if (!children) break;
        }
        return n => n.Status == "PUBLISHED" && (n.RecipientSnapshot != null ? n.RecipientSnapshot.Contains(user.Id) : n.AudienceType switch
        {
            "ALL" => true, "ORG" => n.AudienceIds.Any(orgs.Contains),
            "ROLE" => n.AudienceIds.Any(roles.Contains), "USER" => n.AudienceIds.Contains(user.Id.ToString()), _ => false
        });
    }

    /// <summary>使用与发布一致的受众算法统计，明细只取前五十人。</summary>
    public PublishPreview Preview(Notice row)
    {
        var ids = Recipients(row, true).ToHashSet();
        var selected = Members.Where(m => ids.Contains(m.Id)).OrderBy(m => m.Id).ToList();
        var orgs = store.Rows<Organization>().ToList().ToDictionary(o => o.Id, o => o.Name);
        var roles = store.Rows<Role>().Where(r => r.Status == 1).ToList().ToDictionary(r => r.Id, r => r.Name);
        var departments = selected.GroupBy(m => m.OrgId).OrderBy(g => g.Key)
            .Select(g => new AudienceCount(g.Key, orgs.GetValueOrDefault(g.Key, ""), g.Count())).ToArray();
        var counts = store.Rows<UserRole>().ToList().Where(r => ids.Contains(r.UserId) && roles.ContainsKey(r.RoleId))
            .GroupBy(r => r.RoleId).OrderBy(g => g.Key)
            .Select(g => new AudienceCount(g.Key, roles[g.Key], g.Select(r => r.UserId).Distinct().Count())).ToArray();
        var excluded = new Dictionary<string, int>
        {
            ["DISABLED"] = store.Rows<User>().Count(u => u.Status != 1),
            ["OUTSIDE_AUDIENCE"] = Members.Count - ids.Count
        };
        return new(row, ids.Count, departments, counts, excluded.Values.Sum(), excluded, selected.Take(50)
            .Select(m => new AudienceUser(m.Id, m.RealName, orgs.GetValueOrDefault(m.OrgId, ""))).ToArray(), ids.Count > 50);
    }
}
