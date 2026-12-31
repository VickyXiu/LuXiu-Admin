using Yitter.IdGenerator;

namespace LuXiu.Application;

/// <summary>一次命令一个执行器。先在内存计算变化，再以审批单版本为并发边界提交整个事务。</summary>
internal sealed partial class OaRuntime
{
    private readonly Store db;
    private readonly User actor;
    private readonly DateTime now;
    private readonly Inbox inbox;
    private readonly OaInstance instance;
    private readonly OaForm form;
    private readonly OaNodeInput[] tree;
    private readonly Dictionary<string, OaNodeInput> nodes;
    private readonly Dictionary<string, JsonElement> data;
    private readonly OaParticipation state;
    private readonly OaPeople people;
    private readonly OaVersion published;
    private readonly OaHooks hooks;
    private readonly List<(string Type, string Key, long? TaskId)> events = [];
    private Dictionary<long, long>? proxies;
    private readonly OaCandidates candidates;
    private readonly bool creating;
    private readonly string previousStatus;
    private readonly List<OaTask> tasks;
    private readonly Dictionary<long, (string Status, long Assignee)> prior;
    private readonly List<OaRecord> records = [];
    private readonly List<OaCc> copies = [];
    private readonly HashSet<long> touched = [];
    private readonly HashSet<long> reminders = [];
    private string? returnedTo;

    internal OaRuntime(Store db, User actor, DateTime now, Inbox inbox, OaCandidates candidates, OaHooks hooks, OaWorkflows workflows, OaInstance instance, OaVersion version)
    {
        this.db = db;
        this.hooks = hooks;
        published = version;
        this.actor = actor;
        this.now = now;
        this.inbox = inbox;
        this.instance = instance;
        previousStatus = instance.Status;
        creating = instance.Id == 0;
        form = OaForm.Frozen(version);
        tree = OaFlow.Read<OaNodeInput[]>(version.NodesJson);
        nodes = OaFlow.Flatten(tree).ToDictionary(n => n.Key);
        this.workflows = workflows;
        checkpoint = workflows.Read(instance);
        state = checkpoint.Participation;
        data = creating ? [] : OaFlow.Read<Dictionary<string, JsonElement>>(instance.DataJson);
        this.candidates = candidates;
        people = new OaPeople(db, instance, state, candidates, data);
        var id = instance.Id;
        var batches = checkpoint.References("batch").ToArray();
        tasks = batches.Length == 0 ? [] : db.Rows<OaTask>().Where(t => t.InstanceId == id && batches.Contains(t.BatchId))
            .OrderBy(t => t.SortNo).ToList();
        prior = tasks.ToDictionary(t => t.Id, t => (t.Status, t.AssigneeId));
    }

    // 提交选人字段时即校验接收权限，避免在后续节点才发现本次指定的人无法办理。
    private void ApplyData(OaNodeInput node, Dictionary<string, JsonElement>? values)
    {
        form.Apply(node, data, values);
        if (values is not { Count: > 0 }) return;
        form.ValidatePeople(db, values);
        foreach (var candidate in nodes.Values.Where(n => n.Selector?.Type == "FORM_USER")
            .DistinctBy(n => (n.Type, n.Selector!.Field)))
        {
            if (!values.TryGetValue(candidate.Selector!.Field!, out var value)) continue;
            var ids = OaForm.UserIds(value);
            if (ids.Length > 0) people.Explicit(ids, candidate.Type == "CC");
        }
    }

    private void Prepare(Dictionary<string, JsonElement> values, Dictionary<string, long[]>? selections)
    {
        people.Snapshot(actor);
        people.Select(tree, selections);
        ApplyData(tree[0], values);
    }

    internal void Start(Dictionary<string, JsonElement> values, Dictionary<string, long[]>? selections)
    {
        instance.Id = YitIdHelper.NextId();
        instance.SerialNo = OaSerialNumber.Create(now);
        Prepare(values, selections);
        events.Add(("START", tree[0].Key, null));
        Record("START", tree[0].Key);
        StartWorkflow();
    }

    private void CheckInitiator(int? version)
    {
        if (instance.InitiatorId != actor.Id) throw Fault.Denied();
        if (instance.Version != Present(version)) throw Fault.Conflict();
        if (instance.Status is not ("RUNNING" or "RETURNED")) throw new Fault(ErrorCodes.OaInstanceClosed);
    }

    internal void Resubmit(OaResubmitInput input)
    {
        CheckInitiator(input.Version);
        if (instance.Status != "RETURNED") throw new Fault(ErrorCodes.OaInstanceClosed);
        if (input.Selections != null) people.Select(tree, input.Selections);
        ApplyData(tree[0], input.Data);
        instance.Status = "RUNNING";
        Record("RESUBMIT", tree[0].Key, comment: input.Comment);
        skipOnEntry = [.. state.Completed, .. state.Waived];
    }

    internal void Withdraw(OaActionInput input)
    {
        CheckInitiator(input.Version);
        Record("WITHDRAW", tree[0].Key, comment: input.Comment);
        events.Add(("WITHDRAW", tree[0].Key, null));
        Finish("WITHDRAWN");
    }

    internal void Remind(OaActionInput input, int seconds)
    {
        CheckInitiator(input.Version);
        if (instance.Status != "RUNNING") throw new Fault(ErrorCodes.OaInstanceClosed);
        if (instance.RemindedAt?.AddSeconds(seconds) > now) throw new Fault(ErrorCodes.OaRemindLimited);
        instance.RemindedAt = now;
        foreach (var task in tasks.Where(t => t.Status == "PENDING"))
        {
            reminders.Add(task.Id);
            Record("REMIND", task.NodeKey, task, task.AssigneeId, comment: input.Comment);
        }
        if (reminders.Count == 0) throw new Fault(ErrorCodes.OaInstanceClosed);
    }

    private void Record(string action, string key, OaTask? task = null, long? target = null,
        string? targetNode = null, string? comment = null) => records.Add(new OaRecord
    {
        Id = YitIdHelper.NextId(), InstanceId = instance.Id, NodeKey = key, TaskId = task?.Id, Action = action,
        OperatorId = actor.Id, OperatorName = actor.RealName, TargetUserId = target, TargetNodeKey = targetNode,
        Comment = Optional(comment, 1000)
    });

    private long? OpenBatch(OaNodeInput node)
    {
        var votes = Plan(node);
        if (votes.Length == 0)
        {
            Record("AUTO_PASS", node.Key);
            return null;
        }
        var batch = YitIdHelper.NextId();
        var auto = votes.Where(v => v.Automatic != null).ToArray();
        if (OaFlow.Passed(node.Mode!, node.Ratio, auto.Length, votes.Length))
        {
            foreach (var vote in auto) Record(vote.Automatic!, node.Key, target: vote.Receiver.Id);
            state.ApprovedBy[node.Key] = auto.Select(v => v.Receiver.Id).ToArray();
            return null;
        }
        bool first = true;
        foreach (var (i, vote) in votes.Index())
        {
            var task = NewTask(node, batch, vote.User, "APPROVAL", i, null);
            if (vote.Automatic != null)
            {
                task.AssigneeId = vote.Receiver.Id;
                task.AssigneeName = vote.Receiver.RealName;
                Record(vote.Automatic, node.Key, task, vote.Receiver.Id);
                EndTask(task, "APPROVED");
                continue;
            }
            if (first || node.Mode != "SEQ") Activate(task, vote.User);
            first = false;
        }
        return batch;
    }

    private OaTask NewTask(OaNodeInput node, long batch, User user, string kind, int index, long? parent)
    {
        var task = new OaTask
        {
            Id = YitIdHelper.NextId(), InstanceId = instance.Id, BatchId = batch, NodeKey = node.Key, NodeName = node.Name,
            Kind = kind, ParentTaskId = parent, SortNo = index, Status = "WAITING",
            OriginalUserId = user.Id, AssigneeId = user.Id, AssigneeName = user.RealName
        };
        tasks.Add(task);
        return task;
    }

    private User Receiver(User original)
    {
        // 同一次流转只读取一次生效中的代理，避免会签逐人查询。
        proxies ??= db.Rows<OaDelegate>().Where(d => d.Status == 1 && d.StartsAt <= now && d.EndsAt > now)
            .Select(d => new { d.UserId, d.AgentId }).ToList().ToDictionary(d => d.UserId, d => d.AgentId);
        var uid = original.Id;
        HashSet<long> seen = [];
        while (proxies.TryGetValue(uid, out var next))
        {
            if (!seen.Add(uid)) throw new Fault(ErrorCodes.OaDelegateInvalid);
            uid = next;
        }
        return uid == original.Id ? original : candidates.One(uid);
    }

    private void Activate(OaTask task, User? original = null)
    {
        var user = Receiver(original ?? candidates.One(task.OriginalUserId));
        if (task.Kind == "APPROVAL" && nodes[task.NodeKey].SelfPolicy == "MANAGER" && user.Id == instance.InitiatorId)
        {
            user = Receiver(people.Manager(instance.InitiatorId));
            if (user.Id == instance.InitiatorId) throw new Fault(ErrorCodes.OaDelegateInvalid);
        }
        if (tasks.Any(t => t.Id != task.Id && t.BatchId == task.BatchId && t.AssigneeId == user.Id &&
            t.Status is not ("CANCELLED" or "REMOVED"))) throw new Fault(ErrorCodes.OaDelegateInvalid);
        if (user.Id != task.OriginalUserId) Record("AUTO_DELEGATE", task.NodeKey, task, user.Id);
        task.Status = "PENDING";
        task.ActivatedAt = now;
        if (task.Kind == "APPROVAL" && nodes[task.NodeKey].CandidatePool == true) task.ClaimState = "OPEN";
        Arrive(task);
        task.AssigneeId = user.Id;
        task.AssigneeName = user.RealName;
    }

    private void Arrive(OaTask task)
    {
        if (nodes[task.NodeKey].Sla is { Hours: decimal hours })
        {
            task.DueAt = now.AddHours((double)hours);
            task.TimeoutAt = null;
        }
        events.Add(("ARRIVE", task.NodeKey, task.Id));
    }

    private void EndTask(OaTask task, string status)
    {
        task.Status = status;
        task.FinishedAt = now;
    }

    private void Finish(string status)
    {
        instance.Status = status;
        instance.FinishedAt = now;
        foreach (var task in tasks.Where(t => t.FinishedAt == null)) EndTask(task, "CANCELLED");
        CancelChildren();
        if (status is "APPROVED" or "REJECTED" or "TERMINATED") events.Add((status, tree[^1].Key, null));
        Record(status, tree[^1].Key);
    }

    private void Copy(string node, User[] users, OaTask? task, string? comment)
    {
        var batch = YitIdHelper.NextId();
        foreach (var user in users)
        {
            copies.Add(new OaCc
            {
                Id = YitIdHelper.NextId(), InstanceId = instance.Id, BatchId = batch, NodeKey = node, RecipientId = user.Id, RecipientName = user.RealName
            });
            Record("CC", node, task, user.Id, comment: comment);
        }
    }

    internal OaInstance Commit(bool notifyParent = true)
    {
        if ((instance.Status is "RETURNED" or "RUNNING") != checkpoint.Bookmarks.Any()) throw OaFlow.Invalid();
        instance.StateJson = workflows.Write(checkpoint);
        instance.DataJson = OaFlow.Write(data);
        if (creating) db.Add(instance);
        else db.Save(instance, instance.Version);
        List<long> closed = [];
        List<OaTask> opened = [];
        foreach (var task in tasks)
        {
            if (prior.TryGetValue(task.Id, out var old))
            {
                if (old == (task.Status, task.AssigneeId) && !touched.Contains(task.Id)) continue;
                db.Save(task, task.Version);
                if (old.Status == "PENDING" && (task.Status != "PENDING" || old.Assignee != task.AssigneeId))
                    closed.Add(task.Id);
                if (old == (task.Status, task.AssigneeId)) continue;
            }
            if (task.Status == "PENDING") opened.Add(task);
        }
        db.AddRange(tasks.Where(t => !prior.ContainsKey(t.Id)));
        OaReader.Names(db, copies, records);
        db.AddRange(records);
        db.AddRange(copies);
        if (previousStatus == "RETURNED") closed.Add(instance.Id);
        inbox.ApprovalEvents(db, instance, opened, copies, closed, tasks.Where(t => reminders.Contains(t.Id)), returnedTo);
        if (published.WebhookCipher != null && events.Count > 0)
            workflows.Run(db.Owner, instance, new PublishCallbacks(this) { Id = "publish" });
        if (notifyParent && !creating && instance.ParentInstanceId.HasValue && instance.FinishedAt.HasValue)
            NotifyParent();
        return instance;
    }
}
