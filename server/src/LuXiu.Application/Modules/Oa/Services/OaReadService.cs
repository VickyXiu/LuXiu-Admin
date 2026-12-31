namespace LuXiu.Application;

/// <summary>详情、打印、评论统一按当前参与节点或监控权限裁剪。</summary>
public sealed class OaReadService(Access access, OaWorkflowService workflows)
{
    private Store Db => access.Current;
    private long Uid => access.User.Id;
    private bool CanReadOwn => access.Permissions.Overlaps(["oa.instance.view", "oa.start"]);
    private bool CanReadTasks => access.Permissions.Contains("oa.task.view");

    // 与 Detail 的本人视角一致。监控权限不会扩大打印范围，未激活的候选任务不授予访问权。
    internal ISugarQueryable<OaInstance> Printable(long? definitionId)
    {
        access.Require("oa.instance.print");
        var own = CanReadOwn;
        var assigned = CanReadTasks;
        var copied = access.Permissions.Contains("oa.cc.view");
        if (!own && !assigned && !copied) throw Fault.Denied();
        var uid = Uid;
        var tenant = Db.Owner;
        return Db.Rows<OaInstance>().WhereIF(definitionId.HasValue, i => i.DefinitionId == definitionId)
            .Where(i => (own && i.InitiatorId == uid) ||
                (assigned && SqlFunc.Subqueryable<OaTask>().Where(t => t.TenantId == tenant && !t.IsDeleted &&
                    t.InstanceId == i.Id && t.AssigneeId == uid && t.ActivatedAt != null).Any()) ||
                (copied && SqlFunc.Subqueryable<OaCc>().Where(c => c.TenantId == tenant && !c.IsDeleted &&
                    c.InstanceId == i.Id && c.RecipientId == uid).Any()));
    }

    internal bool Monitoring(string? scope)
    {
        if (scope is null or "MINE") return false;
        if (scope != "ALL") throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "scope"));
        access.Require("oa.monitor");
        return true;
    }

    internal OaInstanceDetail Detail(long id, long? taskId, long? ccId, string? scope = null)
    {
        var monitor = Monitoring(scope);
        if (monitor && (taskId != null || ccId != null)) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "scope"));
        if (ccId != null && taskId != null) throw Fault.Denied();
        var row = Db.Get<OaInstance>(id);
        var owner = !monitor && row.InitiatorId == Uid && CanReadOwn;
        var tasks = Db.Rows<OaTask>().Where(t => t.InstanceId == id).OrderBy(t => t.Id).ToArray();
        var copies = Db.Rows<OaCc>().Where(c => c.InstanceId == id).OrderBy(c => c.Id).ToArray();
        var version = Db.Get<OaVersion>(row.ProcessVersionId);
        var tree = OaFlowService.Read<OaNodeInput[]>(version.NodesJson);
        OaActionPolicy? policy = null;
        var permissions = monitor ? OaFormService.MonitorPermissions(tree) :
            ParticipantPermissions(tree, row, tasks, copies, owner, taskId, ccId, out policy);
        var data = OaFlowService.Read<Dictionary<string, JsonElement>>(row.DataJson)
            .Where(p => permissions.ContainsKey(p.Key)).ToDictionary();
        var records = Db.Rows<OaRecord>().Where(r => r.InstanceId == id).OrderBy(r => r.Id).ToArray();
        Names(Db, copies, records);
        var children = Db.Rows<OaInstance>().Where(i => i.ParentInstanceId == id)
            .OrderBy(i => i.Id).Select(i => new { i.Id, i.ParentNodeKey, i.Status }).ToList()
            .Select(i => new OaChildLink(i.Id, i.ParentNodeKey!, i.Status)).ToArray();
        return new(row, OaFormService.Frozen(version).Visible(permissions), permissions, data, tasks, records, copies,
            !monitor && version.PrintTemplateVersionId.HasValue && access.Permissions.Contains("oa.instance.print"),
            owner && row.Status == "RETURNED" ? OaFlowService.Selections(tree) : [], OaGraphProjectionService.Create(tree, row, records, workflows.Read(row)), policy, children);
    }

    private Dictionary<string, string> ParticipantPermissions(OaNodeInput[] tree, OaInstance row,
        OaTask[] tasks, OaCc[] copies, bool owner, long? taskId, long? ccId, out OaActionPolicy? policy)
    {
        policy = null;
        var uid = Uid;
        var node = tree[0];
        var editable = false;
        var mine = tasks.Where(t => t.AssigneeId == uid && t.ActivatedAt.HasValue && CanReadTasks);
        var task = taskId.HasValue ? mine.SingleOrDefault(t => t.Id == taskId) :
            mine.OrderBy(t => t.Status == "PENDING").ThenBy(t => t.Id).LastOrDefault();
        if (ccId.HasValue || !owner && task == null && taskId == null)
        {
            access.Require("oa.cc.view");
            var copy = copies.LastOrDefault(c => c.RecipientId == uid && (!ccId.HasValue || c.Id == ccId)) ?? throw Fault.Denied();
            node = OaFlowService.Flatten(tree).Single(n => n.Key == copy.NodeKey);
        }
        else if (taskId.HasValue || !owner)
        {
            if (task == null) throw Fault.Denied();
            node = OaFlowService.Flatten(tree).Single(n => n.Key == task.NodeKey);
            policy = new(node.Key, node.AllowedActions, node.SignatureRequired, node.CandidatePool);
            editable = task.Status == "PENDING" && task.ClaimState != "OPEN" && access.Permissions.Contains("oa.task.approve");
        }
        else editable = row.Status == "RETURNED" && access.Permissions.Contains("oa.start");

        return OaFormService.Permissions(node, editable);
    }

    // 在提交时存入姓名快照。对已有历史记录，按当前租户批量解析姓名，不将账号 ID 当作姓名。
    internal static void Names(Store db, IEnumerable<OaCc> copies, IEnumerable<OaRecord> records)
    {
        var missing = copies.Where(c => c.RecipientName == null).ToList();
        var targets = records.Where(r => r.TargetUserId != null && r.TargetUserName == null).ToList();
        var ids = missing.Select(c => c.RecipientId).Concat(targets.Select(r => r.TargetUserId!.Value)).Distinct().ToArray();
        if (ids.Length == 0) return;
        var names = OaOutputService.Accounts(db, ids);
        foreach (var copy in missing) copy.RecipientName = names.GetValueOrDefault(copy.RecipientId);
        foreach (var entry in targets) entry.TargetUserName = names.GetValueOrDefault(entry.TargetUserId!.Value);
    }
}
