namespace LuXiu.Application;

/// <summary>按发起人所在租户解析当前有效账号，发起时保留组织与岗位的条件判断快照。</summary>
internal sealed class OaParticipantService(Store db, OaInstance instance, OaParticipation state, OaCandidateService candidates, Dictionary<string, JsonElement> data)
{
    internal void Snapshot(User initiator)
    {
        var uid = initiator.Id;
        var orgIds = db.Rows<UserOrganization>().Where(a => a.UserId == uid).Select(a => a.OrgId).ToList();
        orgIds.Add(initiator.OrgId);
        state.Organizations = db.Rows<Organization>().Where(o => o.Status == 1 && orgIds.Contains(o.Id)).Select(o => o.Id).ToArray();
        var positionIds = db.Rows<UserPosition>().Where(a => a.UserId == uid).Select(a => a.PosId).ToList();
        positionIds.Add(initiator.PosId);
        state.Positions = db.Rows<Position>().Where(p => p.Status == 1 && positionIds.Contains(p.Id)).Select(p => p.Id).ToArray();
    }

    internal void Select(OaNodeInput[] nodes, Dictionary<string, long[]>? selections)
    {
        var allowed = OaFlowService.Selections(nodes).ToDictionary(n => n.NodeKey);
        var supplied = selections ?? [];
        if (supplied.Count != allowed.Count || supplied.Keys.Any(k => !allowed.ContainsKey(k))) throw OaFlowService.AssigneeError();
        foreach (var (key, ids) in supplied) Explicit(ids, allowed[key].Type == "CC");
        state.Selections = supplied;
    }

    internal User[] Explicit(long[] ids, bool copy)
    {
        if (ids is not { Length: >= 1 and <= 100 } || ids.Distinct().Count() != ids.Length)
            throw OaFlowService.AssigneeError();
        var users = candidates.Filter(ids, copy);
        if (users.Length != ids.Length) throw OaFlowService.AssigneeError();
        return users;
    }

    private long[] Managers(int levels, bool chain, HashSet<long>? stopAt = null)
    {
        var uid = instance.InitiatorId;
        HashSet<long> seen = [uid];
        List<long> managers = [];
        for (int i = 1; i <= levels; i++)
        {
            var manager = db.Rows<User>().Where(u => u.Id == uid && u.Status == 1).Select(u => u.ManagerUserId).First();
            if (manager == null) break;
            uid = manager.Value;
            if (!seen.Add(uid)) throw OaFlowService.AssigneeError();
            if (chain || i == levels) managers.Add(uid);
            if (stopAt?.Contains(uid) == true) return managers.ToArray();
        }
        // 配置了终止角色或岗位而链条中无人匹配时，交由显式空人策略处理。
        return stopAt == null ? managers.ToArray() : [];
    }

    private long[] FromRole(long[] ids)
    {
        var active = db.Rows<Role>().Where(r => r.Status == 1 && ids.Contains(r.Id)).Select(r => r.Id).ToList();
        return db.Rows<UserRole>().Where(r => active.Contains(r.RoleId)).Select(r => r.UserId).ToList()
            .Distinct().Order().ToArray();
    }

    private long[] FromPosition(long[] ids)
    {
        var active = db.Rows<Position>().Where(p => p.Status == 1 && ids.Contains(p.Id)).Select(p => p.Id).ToList();
        var users = db.Rows<UserPosition>().Where(p => active.Contains(p.PosId)).Select(p => p.UserId).ToList();
        users.AddRange(db.Rows<User>().Where(u => active.Contains(u.PosId)).Select(u => u.Id).ToList());
        return users.Distinct().Order().ToArray();
    }

    private long[] Leader()
    {
        var org = instance.InitiatorOrgId;
        var row = db.Rows<Organization>().First(o => o.Id == org && o.Status == 1);
        return row?.LeaderUserId is long leader ? [leader] : [];
    }

    internal User[] Resolve(OaNodeInput node)
    {
        var rule = node.Selector!;
        var ids = rule.Type switch
        {
            "USER" => rule.Ids!,
            "POSITION" => FromPosition(rule.Ids!),
            "ROLE" => FromRole(rule.Ids!),
            "MANAGER" => Managers(rule.Levels!.Value, false),
            "MANAGER_CHAIN" when rule.UntilRoleId is long role => Managers(100, true, FromRole([role]).ToHashSet()),
            "MANAGER_CHAIN" when rule.UntilPositionId is long pos => Managers(100, true, FromPosition([pos]).ToHashSet()),
            "MANAGER_CHAIN" => Managers(rule.Levels!.Value, true),
            "FORM_USER" => OaFormService.UserIds(data.GetValueOrDefault(rule.Field!)),
            "ORG_LEADER" => Leader(),
            "SELF_SELECT" => state.Selections[node.Key],
            _ => throw OaFlowService.AssigneeError()
        };
        var users = candidates.Filter(ids, node.Type == "CC");
        if (rule.Type == "FORM_USER" && users.Length != ids.Length) throw OaFlowService.AssigneeError();
        if (users.Length == 0)
        {
            if (node.EmptyPolicy == "AUTO_PASS") return [];
            var fallback = node.EmptyPolicy switch
            {
                "MANAGER" => Managers(1, false),
                "ADMIN" => db.Rows<User>().Where(u => u.Status == 1 && (u.AccountType == 888 || u.AccountType == 999))
                    .OrderBy(u => u.Id).Select(u => u.Id).ToArray(),
                _ => throw OaFlowService.AssigneeError()
            };
            users = candidates.Filter(fallback, node.Type == "CC");
        }
        if (node.SelfPolicy == "MANAGER" && users.Any(u => u.Id == instance.InitiatorId))
        {
            var manager = Manager(instance.InitiatorId);
            users = users.Select(u => u.Id == instance.InitiatorId ? manager : u).DistinctBy(u => u.Id).ToArray();
        }
        return users.Length is > 0 and <= 500 ? users : throw OaFlowService.AssigneeError();
    }

    internal User Manager(long userId)
    {
        var manager = db.Rows<User>().Where(u => u.Id == userId && u.Status == 1).Select(u => u.ManagerUserId).First();
        if (manager == null || manager == userId) throw OaFlowService.AssigneeError();
        return candidates.One(manager.Value);
    }
}
