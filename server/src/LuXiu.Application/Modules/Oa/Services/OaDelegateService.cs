namespace LuXiu.Application;

/// <summary>个人离岗代理。按任务变为待办的时点确定最终接收人。</summary>
public sealed class OaDelegateService(Access access, OaCandidateService candidates)
{
    private Store Db => access.Current;

    internal Page<OaDelegate> List(Query q)
    {
        var actor = access.User.Id;
        q.SortOrder ??= "desc";
        return q.Read(Db.Rows<OaDelegate>().Where(d => d.UserId == actor)
            .WhereIF(q.Status.HasValue, d => d.Status == q.Status), "startsAt");
    }

    private OaDelegate Own(long id)
    {
        var row = Db.Get<OaDelegate>(id);
        return row.UserId == access.User.Id ? row : throw Fault.Denied();
    }

    private static Fault Invalid() => new(ErrorCodes.OaDelegateInvalid);

    internal OaDelegate Save(long? id, OaDelegateInput input) => Db.Atomic(() =>
    {
        // 对同一租户的代理配置串行校验，防止两笔并发写入组合出一个环。
        var tenant = Db.Owner;
        Db.Db.Updateable<DictType>().SetColumns(x => x.Version == x.Version)
            .Where(x => x.TenantId == tenant && x.Code == OaFlowService.CategoryCode && !x.IsDeleted).ExecuteCommand();
        var row = id.HasValue ? Own(id.Value) : new OaDelegate { UserId = access.User.Id };
        row.Status = Status(input.Status);
        row.AgentId = Present(input.AgentId);
        row.StartsAt = Present(input.StartsAt).ToUniversalTime();
        row.EndsAt = Present(input.EndsAt).ToUniversalTime();
        row.Remark = Optional(input.Remark, 500);
        var agent = row.AgentId;
        if (row.UserId == agent || row.StartsAt >= row.EndsAt ||
            !candidates.Users(false).Any(u => u.Id == agent)) throw Invalid();
        if (row.Status == 1)
        {
            var begin = row.StartsAt;
            var end = row.EndsAt;
            var current = row.Id;
            var overlapping = Db.Rows<OaDelegate>().Where(d => d.Status == 1 && d.Id != current &&
                d.StartsAt < end && d.EndsAt > begin).ToList();
            if (overlapping.Any(d => d.UserId == row.UserId)) throw new Fault(ErrorCodes.OaDelegateOverlap);
            ValidateChain(row, overlapping.ToLookup(d => d.UserId));
        }
        return id.HasValue ? Db.Save(row, Present(input.Version)) : Db.Add(row);
    });

    // 只有整条路径存在共同生效时段才算循环。
    private static void ValidateChain(OaDelegate row, ILookup<long, OaDelegate> byUser)
    {
        var pending = new Queue<(long User, DateTime From, DateTime To)>();
        pending.Enqueue((row.AgentId, row.StartsAt, row.EndsAt));
        HashSet<(long, DateTime, DateTime)> visited = [];
        while (pending.TryDequeue(out var link))
        {
            if (link.User == row.UserId || !visited.Add(link)) throw Invalid();
            foreach (var next in byUser[link.User])
            {
                var from = link.From > next.StartsAt ? link.From : next.StartsAt;
                var to = link.To < next.EndsAt ? link.To : next.EndsAt;
                if (from < to) pending.Enqueue((next.AgentId, from, to));
            }
        }
    }

    internal bool Delete(long id, int? version)
    {
        var row = Own(id);
        if (row.Version != Present(version)) throw Fault.Conflict();
        Db.Remove(row);
        return true;
    }
}
