using Yitter.IdGenerator;
using Elsa.Extensions;
using Fault = LuXiu.Core.Fault;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using System.Globalization;

namespace LuXiu.Application;

/// <summary>一次命令一个执行器。先在内存计算变化，再以审批单版本为并发边界提交整个事务。</summary>
internal sealed class OaRuntimeService
{
    private readonly Store db;
    private readonly User actor;
    private readonly DateTime now;
    private readonly InboxService inbox;
    private readonly OaInstance instance;
    private readonly OaFormService form;
    private readonly OaNodeInput[] tree;
    private readonly Dictionary<string, OaNodeInput> nodes;
    private readonly Dictionary<string, JsonElement> data;
    private readonly OaParticipation state;
    private readonly OaParticipantService people;
    private readonly OaVersion published;
    private readonly OaWebhookService hooks;
    private readonly List<(string Type, string Key, long? TaskId)> events = [];
    private Dictionary<long, long>? proxies;
    private readonly OaCandidateService candidates;
    private readonly bool creating;
    private readonly string previousStatus;
    private readonly List<OaTask> tasks;
    private readonly Dictionary<long, (string Status, long Assignee)> prior;
    private readonly List<OaRecord> records = [];
    private readonly List<OaCc> copies = [];
    private readonly HashSet<long> touched = [];
    private readonly HashSet<long> reminders = [];
    private string? returnedTo;

    internal OaRuntimeService(Store db, User actor, DateTime now, InboxService inbox, OaCandidateService candidates, OaWebhookService hooks, OaWorkflowService workflows, OaInstance instance, OaVersion version)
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
        form = OaFormService.Frozen(version);
        tree = OaFlowService.Read<OaNodeInput[]>(version.NodesJson);
        nodes = OaFlowService.Flatten(tree).ToDictionary(n => n.Key);
        this.workflows = workflows;
        checkpoint = workflows.Read(instance);
        state = checkpoint.Participation;
        data = creating ? [] : OaFlowService.Read<Dictionary<string, JsonElement>>(instance.DataJson);
        this.candidates = candidates;
        people = new OaParticipantService(db, instance, state, candidates, data);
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
            var ids = OaFormService.UserIds(value);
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
        if (OaFlowService.Passed(node.Mode!, node.Ratio, auto.Length, votes.Length))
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
        if ((instance.Status is "RETURNED" or "RUNNING") != checkpoint.Bookmarks.Any()) throw OaFlowService.Invalid();
        instance.StateJson = workflows.Write(checkpoint);
        instance.DataJson = OaFlowService.Write(data);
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
        OaReadService.Names(db, copies, records);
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

    #region 工作流活动与书签

    internal static readonly Type[] ActivityTypes =
    [
        typeof(Workflow), typeof(Sequence), typeof(If), typeof(Switch), typeof(Fork), typeof(Finish),
        typeof(Submission), typeof(Approval), typeof(SubProcess), typeof(CarbonCopy), typeof(EndProcess),
        typeof(Branch), typeof(Step), typeof(PublishCallbacks)
    ];

    private readonly OaWorkflowService workflows;
    private OaCheckpoint checkpoint;
    private Action<OaRuntimeService>? command;
    private long? taskBatch, completedChild;
    private bool reenter;
    private HashSet<string>? skipOnEntry;

    // 由命令入口绑定目标任务。不同并行分支只恢复各自的书签，投票人的权限与版本仍在活动内校验。
    internal OaRuntimeService Target(OaTask task)
    {
        taskBatch = task.BatchId;
        return this;
    }

    internal void Apply(Action<OaRuntimeService> action)
    {
        var bookmark = taskBatch is long batch ? checkpoint.Find("batch", batch) ?? throw Closed()
            : checkpoint.Bookmarks.FirstOrDefault() ?? throw new Fault(ErrorCodes.OaInstanceClosed);
        ResumeAt(bookmark, action);
    }

    private void ResumeAt(Bookmark bookmark, Action<OaRuntimeService> action)
    {
        command = action;
        var next = workflows.Run(db.Owner, instance, Graph(), checkpoint.Workflow, bookmark);
        if (command != null) throw OaFlowService.Invalid();
        if (reenter)
        {
            // 退回或跳转显式结束旧图，丢弃所有旧书签。仅此次重入跳过已完成或经干预豁免的前驱。
            skipOnEntry = [.. state.Completed, .. state.Waived];
            reenter = false;
            StartWorkflow();
        }
        else checkpoint = new(next, state);
    }

    private void StartWorkflow() => checkpoint = new(workflows.Run(db.Owner, instance, Graph()), state);

    // 设计器 DTO 只负责图定义。Sequence、Switch、Fork 的推进、分支汇聚和恢复完全交给 Elsa。
    private Sequence Graph() => SequenceOf("root", tree);

    private Sequence SequenceOf(string id, OaNodeInput[] sequence)
    {
        var result = new Sequence { Id = id };
        foreach (var node in sequence)
        {
            IActivity activity = node.Type switch
            {
                "START" => new Submission(this, node),
                "APPROVAL" => new Approval(this, node),
                "SUB_PROCESS" => new SubProcess(this, node),
                "CC" => new CarbonCopy(this, node),
                "END" => new EndProcess(this, node),
                "CONDITION" or "PARALLEL" or "INCLUSIVE" => Gateway(node),
                _ => throw OaFlowService.Invalid()
            };
            activity.Id = $"node:{node.Key}";
            result.Activities.Add(node.Type == "START" ? activity :
                new If(() => skipOnEntry?.Contains(node.Key) != true) { Id = $"enter:{node.Key}", Then = activity });
        }
        return result;
    }

    private Sequence Gateway(OaNodeInput node)
    {
        IActivity Lane(int index)
        {
            var id = $"{node.Key}:{index}";
            return new Sequence
            {
                Id = $"lane:{id}",
                Activities =
                {
                    new Branch(this, node, index) { Id = $"branch:{id}" },
                    SequenceOf($"path:{id}", node.Branches![index].Nodes)
                }
            };
        }
        return new Sequence
        {
            Activities =
            {
                new Step(() => PreviewStep(node)) { Id = $"arrive:{node.Key}" },
                OaGatewayService.Build(node, data, state, Lane),
                new Step(() => state.Completed.Add(node.Key)) { Id = $"joined:{node.Key}" }
            }
        };
    }

    private sealed class Step(Action execute) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context) => execute();
    }

    private sealed class Branch(OaRuntimeService run, OaNodeInput node, int index) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (!run.state.Branches.TryGetValue(node.Key, out var selected))
                run.state.Branches[node.Key] = selected = [];
            if (selected.Contains(index)) return;
            selected.Add(index);
            if (run.preview == null && node.Type != "PARALLEL")
                run.Record("BRANCH", node.Key, targetNode: node.Branches![index].Nodes[0].Key);
        }
    }

    // 审批、发起人重提及同步子流程都是可恢复的阻塞活动。书签回调必须是可重建的实例方法。
    private abstract class Waiting(OaRuntimeService run, OaNodeInput node) : Activity
    {
        protected OaRuntimeService Owner { get; } = run;
        protected OaNodeInput Node { get; } = node;
        [Port] public Finish Stop { get; } = new() { Id = $"stop:{node.Key}" };

        protected abstract (string Kind, long Id)? Open();
        protected abstract bool Pending(IDictionary<string, string> metadata);

        protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
        {
            if (!Owner.PreviewStep(Node) && Open() is { } link)
            {
                context.CreateBookmark(Continue, new Dictionary<string, string>
                {
                    ["node"] = Node.Key, [link.Kind] = link.Id.ToString(CultureInfo.InvariantCulture)
                });
                return;
            }
            await Complete(context);
        }

        protected async ValueTask Continue(ActivityExecutionContext context)
        {
            var metadata = context.Bookmarks.Single().Metadata!;
            var apply = Owner.command ?? throw OaFlowService.Invalid();
            Owner.command = null;
            apply(Owner);
            if (Owner.reenter || Owner.instance.FinishedAt.HasValue)
                await context.ScheduleActivityAsync(Stop);
            else if (Pending(metadata))
                context.CreateBookmark(Continue, metadata);
            else
                await Complete(context);
        }

        private ValueTask Complete(ActivityExecutionContext context)
        {
            Owner.state.Completed.Add(Node.Key);
            return context.CompleteActivityAsync();
        }
    }

    private sealed class Submission(OaRuntimeService run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.instance.Status == "RETURNED" ? ("submit", Owner.instance.Id) : null;
        protected override bool Pending(IDictionary<string, string> metadata) => Owner.instance.Status == "RETURNED";
    }

    private sealed class Approval(OaRuntimeService run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.OpenBatch(Node) is long batch ? ("batch", batch) : null;

        protected override bool Pending(IDictionary<string, string> metadata)
        {
            var batch = long.Parse(metadata["batch"], CultureInfo.InvariantCulture);
            return Owner.tasks.Any(task => task.BatchId == batch && task.FinishedAt == null);
        }
    }

    private sealed class SubProcess(OaRuntimeService run, OaNodeInput node) : Waiting(run, node)
    {
        protected override (string, long)? Open() => Owner.StartChild(Node) is long id ? ("child", id) : null;
        protected override bool Pending(IDictionary<string, string> metadata) =>
            Owner.completedChild != long.Parse(metadata["child"], CultureInfo.InvariantCulture);
    }

    private sealed class CarbonCopy(OaRuntimeService run, OaNodeInput node) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (run.PreviewStep(node)) return;
            var recipients = run.people.Resolve(node);
            if (recipients.Length > 0) run.Copy(node.Key, recipients, null, null);
            else run.Record("AUTO_PASS", node.Key);
            run.state.Completed.Add(node.Key);
        }
    }

    private sealed class EndProcess(OaRuntimeService run, OaNodeInput node) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context)
        {
            if (run.PreviewStep(node)) return;
            run.state.Completed.Add(node.Key);
            run.Finish("APPROVED");
        }
    }

    // 回调只在本地事务内写入 CAP 发件箱，投递由消费者在提交后执行。
    private sealed class PublishCallbacks(OaRuntimeService run) : CodeActivity
    {
        protected override void Execute(ActivityExecutionContext context) =>
            run.hooks.Enqueue(run.db, run.published, run.instance, run.events, run.now);
    }

    #endregion

    #region 任务办理与加减签

    private static Fault Closed() => new(ErrorCodes.OaTaskClosed);
    private static Fault SignError() => new(ErrorCodes.OaSignInvalid);
    private static Fault ReturnError() => new(ErrorCodes.OaReturnInvalid);

    private OaTask Own(long id, bool allowBlocked = false)
    {
        if (instance.Status != "RUNNING") throw Closed();
        var task = tasks.FirstOrDefault(t => t.Id == id) ?? throw Closed();
        if (task.AssigneeId != actor.Id) throw Fault.Denied();
        if (task.Status != "PENDING" && !(allowBlocked && task.Status is "BLOCKED" or "AFTER")) throw Closed();
        return task;
    }

    private OaTask Take(long id, int? version, string action, bool allowBlocked = false)
    {
        var task = Own(id, allowBlocked);
        if (task.Version != Present(version)) throw Fault.Conflict();
        if (nodes[task.NodeKey].AllowedActions is { } allowed && !allowed.Contains(action))
            throw new Fault(ErrorCodes.OaActionDisabled);
        if (task.ClaimState == "OPEN" && action != "CLAIM") throw new Fault(ErrorCodes.OaClaimInvalid);
        touched.Add(id);
        return task;
    }

    internal void Decide(long id, int? version, bool approve, string? comment, Dictionary<string, JsonElement>? changes,
        FileService files, long[]? attachments, long? signatureId)
    {
        var action = approve ? "APPROVE" : "REJECT";
        var task = Take(id, version, action);
        if (approve) ApplyData(nodes[task.NodeKey], changes);
        Record(action, task.NodeKey, task, comment: comment);
        Attach(files, task, attachments, signatureId);
        ResolveDecision(task, approve);
    }

    private void Attach(FileService files, OaTask task, long[]? attachments, long? signatureId)
    {
        OaEvidenceService.Check(db, files, actor.Id, task.Id, attachments, signatureId, nodes[task.NodeKey].SignatureRequired == true);
        records[^1].AttachmentIdsJson = attachments is { Length: > 0 } ? OaFlowService.Write(attachments) : null;
        records[^1].SignatureFileId = signatureId;
    }

    private void ResolveDecision(OaTask task, bool approve)
    {
        events.Add((approve ? "APPROVE" : "REJECT", task.NodeKey, task.Id));

        // 委派只收集意见，受托人不能替原办理人形成最终投票。
        if (task.Kind == "DELEGATE")
        {
            EndTask(task, approve ? "APPROVED" : "REJECTED");
            Resume(task);
            return;
        }
        if (!approve)
        {
            EndTask(task, "REJECTED");
            Finish("REJECTED");
            return;
        }
        if (task.Kind == "PRE_SIGN")
        {
            EndTask(task, "APPROVED");
            Resume(task);
            return;
        }
        if (task.Kind == "POST_SIGN")
        {
            EndTask(task, "APPROVED");
            task = Parent(task);
        }
        CompleteOrDefer(task);
    }

    private OaTask Parent(OaTask task) => tasks.Single(t => t.Id == task.ParentTaskId && t.BatchId == task.BatchId);

    private void Resume(OaTask child)
    {
        var parent = Parent(child);
        parent.Status = "PENDING";
        Arrive(parent);
        Record("RESUME", parent.NodeKey, parent, parent.AssigneeId);
    }

    private void CompleteOrDefer(OaTask task)
    {
        var next = tasks.Where(t => t.ParentTaskId == task.Id && t.Kind == "POST_SIGN" && t.Status == "WAITING")
            .MinBy(t => t.SortNo);
        if (next != null)
        {
            task.Status = "AFTER";
            Activate(next);
            return;
        }
        EndTask(task, "APPROVED");
        Tally(task);
    }

    private void Tally(OaTask task)
    {
        var node = nodes[task.NodeKey];
        var voters = tasks.Where(t => t.BatchId == task.BatchId && t.Kind == "APPROVAL" &&
            t.Status is not ("REMOVED" or "CANCELLED")).ToArray();
        var yes = voters.Count(t => t.Status == "APPROVED");
        if (voters.Length == 0) throw SignError();
        if (OaFlowService.Passed(node.Mode!, node.Ratio, yes, voters.Length))
        {
            foreach (var other in tasks.Where(t => t.BatchId == task.BatchId && t.FinishedAt == null)) EndTask(other, "CANCELLED");
            state.Reviewed.Add(node.Key);
            state.ApprovedBy[node.Key] = voters.Where(t => t.Status == "APPROVED").Select(t => t.AssigneeId).ToArray();
        }
        else if (node.Mode == "SEQ" && voters.All(t => t.Status is "APPROVED" or "WAITING"))
        {
            Activate(voters.Where(t => t.Status == "WAITING").MinBy(t => t.SortNo)!);
        }
    }

    internal void Assign(long id, OaAssignInput input, string action)
    {
        var task = Take(id, input.Version, action);
        var user = candidates.One(Present(input.TargetUserId));
        if (tasks.Any(t => t.BatchId == task.BatchId && (t.AssigneeId == user.Id || t.OriginalUserId == user.Id)
            && t.Status is not ("REMOVED" or "CANCELLED"))) throw SignError();
        Record(action, task.NodeKey, task, user.Id, comment: input.Comment);
        if (action == "TRANSFER")
        {
            Reassign(task, user);
            return;
        }
        if (task.Kind != "APPROVAL") throw SignError();
        var kind = action switch
        {
            "DELEGATE" => "DELEGATE",
            "ADD_BEFORE" => "PRE_SIGN",
            "ADD_AFTER" => "POST_SIGN",
            _ => throw SignError()
        };
        var child = NewTask(nodes[task.NodeKey], task.BatchId, user, kind,
            tasks.Count(t => t.ParentTaskId == id), id);
        if (kind != "POST_SIGN")
        {
            task.Status = "BLOCKED";
            Activate(child, user);
        }
    }

    internal void RemoveSigner(long id, OaRemoveSignInput input)
    {
        var task = Take(id, input.Version, "REMOVE_SIGN", true);
        var targetId = Present(input.TargetTaskId);
        var target = tasks.SingleOrDefault(t => t.BatchId == task.BatchId && t.Id == targetId);
        if (task.Kind != "APPROVAL" || target == null || target.Id == id || target.Status is not ("PENDING" or "WAITING") ||
            target.Kind == "DELEGATE" || target.ParentTaskId.HasValue && target.ParentTaskId != id ||
            target.Kind == "APPROVAL" && task.Status != "PENDING") throw SignError();
        EndTask(target, "REMOVED");
        Record("REMOVE_SIGN", task.NodeKey, task, target.AssigneeId, comment: input.Comment);
        if (target.Kind == "PRE_SIGN") Resume(target);
        else if (target.Kind == "POST_SIGN")
        {
            if (task.Status == "AFTER" && !tasks.Any(t => t.ParentTaskId == id && t.Status == "PENDING"))
                CompleteOrDefer(task);
        }
        else
        {
            foreach (var child in tasks.Where(t => t.ParentTaskId == target.Id && t.FinishedAt == null)) EndTask(child, "CANCELLED");
            Tally(task);
        }
    }

    internal void SendCopies(long id, OaCcInput input)
    {
        var task = Take(id, input.Version, "CC");
        Copy(task.NodeKey, people.Explicit(input.RecipientIds, true), task, input.Comment);
    }

    // 只允许回到串行前驱。处于同一个并行网关中的其他分支不是当前节点的前驱。
    private HashSet<string> Predecessors(string target, out HashSet<string> enclosing)
    {
        HashSet<string> before = [];
        HashSet<string> ancestors = [];
        void Walk(OaNodeInput[] sequence)
        {
            foreach (var node in sequence)
            {
                if (node.Key == target) return;
                var lane = node.Branches?.FirstOrDefault(b => OaFlowService.Flatten(b.Nodes).Any(n => n.Key == target));
                if (lane != null)
                {
                    ancestors.Add(node.Key);
                    Walk(lane.Nodes);
                    return;
                }
                before.UnionWith(OaFlowService.Flatten([node]).Select(n => n.Key));
            }
        }
        Walk(tree);
        enclosing = ancestors;
        return before;
    }

    internal OaReturnNode[] ReturnNodes(long id)
    {
        var current = Own(id);
        if (current.Kind == "DELEGATE" || current.ClaimState == "OPEN" ||
            nodes[current.NodeKey].AllowedActions is { } actions && !actions.Contains("RETURN")) return [];
        var before = Predecessors(current.NodeKey, out _);
        return nodes.Values.Where(n => before.Contains(n.Key) && (n.Type == "START" || state.Reviewed.Contains(n.Key)))
            .Select(n => new OaReturnNode(n.Key, n.Name, n.Type)).ToArray();
    }

    internal void Return(long id, OaReturnInput input, FileService files)
    {
        var task = Take(id, input.Version, "RETURN");
        var target = ReturnNodes(id).SingleOrDefault(n => n.Key == input.TargetNodeKey) ?? throw ReturnError();
        Record("RETURN", task.NodeKey, task, targetNode: target.Key, comment: input.Comment);
        Attach(files, task, input.AttachmentIds, input.SignatureFileId);
        events.Add(("RETURN", task.NodeKey, task.Id));
        EndTask(task, "RETURNED");
        CancelOpen();
        returnedTo = target.Key;
        if (target.Type == "START")
        {
            // 直达保留已完成节点及网关的选择。再次推进时同时重开未完成的兄弟分支，
            // 不能让一条分支的退回使并行或包容网关绕过其它必经审批。
            if (nodes[task.NodeKey].ResubmitMode != "DIRECT_BACK") MoveTo(target.Key, false);
            instance.Status = "RETURNED";
        }
        else
        {
            MoveTo(target.Key, false);
        }
    }

    private void CancelOpen()
    {
        foreach (var other in tasks.Where(t => t.FinishedAt == null)) EndTask(other, "CANCELLED");
        reenter = true;
        CancelChildren();
    }

    // 普通退回沿用原分支。管理跳转只走包含目标的分支，不伪造被跳过节点的通过记录。
    private void MoveTo(string key, bool direct)
    {
        var before = Predecessors(key, out var enclosing);
        state.Completed.IntersectWith(before);
        state.Reviewed.IntersectWith(before);
        state.Waived.IntersectWith(before);
        foreach (var old in state.ApprovedBy.Keys.Where(k => !before.Contains(k)).ToArray())
            state.ApprovedBy.Remove(old);
        foreach (var old in state.Branches.Keys.Where(k => !before.Contains(k) && !enclosing.Contains(k)).ToArray())
            state.Branches.Remove(old);
        if (!direct) return;
        state.Waived.UnionWith(before.Except(state.Completed));
        foreach (var parent in enclosing)
        {
            var gateway = nodes[parent];
            var index = Array.FindIndex(gateway.Branches!, b => OaFlowService.Flatten(b.Nodes).Any(n => n.Key == key));
            state.Branches[parent] = [index];
        }
    }

    #endregion

    #region 流程干预

    private static Fault ClaimError() => new(ErrorCodes.OaClaimInvalid);

    internal void Claim(long id, OaActionInput input, bool claim)
    {
        var action = claim ? "CLAIM" : "UNCLAIM";
        var task = Take(id, input.Version, action);
        if (task.ClaimState != (claim ? "OPEN" : "CLAIMED") ||
            tasks.Any(t => t.ParentTaskId == task.Id && t.Status != "REMOVED")) throw ClaimError();
        SetClaim(task, claim);
        Record(action, task.NodeKey, task, comment: input.Comment);
    }

    private void SetClaim(OaTask task, bool claim)
    {
        task.ClaimedAt = claim ? now : null;
        task.ClaimState = claim ? "CLAIMED" : "OPEN";
        foreach (var peer in tasks.Where(t => t.BatchId == task.BatchId && t.Id != task.Id &&
            t.ClaimState == (claim ? "OPEN" : "RESERVED") && t.FinishedAt == null))
        {
            peer.ClaimState = claim ? "RESERVED" : "OPEN";
            peer.Status = claim ? "RESERVED" : "PENDING";
        }
    }

    private void Reassign(OaTask task, User user, bool restartDeadline = true)
    {
        var receiver = Receiver(user);
        if (receiver.Id == task.AssigneeId || tasks.Any(t => t.BatchId == task.BatchId && t.AssigneeId == receiver.Id &&
            t.Status is not ("REMOVED" or "CANCELLED" or "RESERVED"))) throw SignError();
        if (task.ClaimState == "OPEN") SetClaim(task, true);
        task.ClaimState = null;
        task.ClaimedAt = null;
        task.AssigneeId = receiver.Id;
        task.AssigneeName = receiver.RealName;
        if (receiver.Id != user.Id) Record("AUTO_DELEGATE", task.NodeKey, task, receiver.Id);
        if (restartDeadline) Arrive(task);
        else events.Add(("ARRIVE", task.NodeKey, task.Id));
    }

    private string CheckIntervention(int? version, string reason)
    {
        if (instance.Version != Present(version)) throw Fault.Conflict();
        if (instance.Status is not ("RUNNING" or "RETURNED")) throw new Fault(ErrorCodes.OaInstanceClosed);
        if (string.IsNullOrWhiteSpace(reason)) throw new Fault(ErrorCodes.OaInterventionInvalid);
        return Required(reason, 1000);
    }

    internal void ApplyTransfer(OaForceTransferInput input)
    {
        var reason = CheckIntervention(input.Version, input.Reason);
        var task = tasks.SingleOrDefault(t => t.Id == input.TaskId && t.Status == "PENDING")
            ?? throw new Fault(ErrorCodes.OaInterventionInvalid);
        // 强制转办从实例入口发起，仍须恢复目标任务所属分支，不能改写其他等待中的书签。
        Target(task).Apply(run =>
        {
            run.Reassign(task, run.candidates.One(Present(input.TargetUserId)));
            run.Record("FORCE_TRANSFER", task.NodeKey, task, task.AssigneeId, comment: reason);
        });
    }

    internal void Terminate(OaTerminateInput input)
    {
        var reason = CheckIntervention(input.Version, input.Reason);
        Record("TERMINATE", tree[^1].Key, comment: reason);
        Finish("TERMINATED");
    }

    internal void Jump(OaJumpInput input)
    {
        var reason = CheckIntervention(input.Version, input.Reason);
        if (!nodes.TryGetValue(input.TargetNodeKey, out var target)) throw new Fault(ErrorCodes.OaInterventionInvalid);
        Record("JUMP", target.Key, targetNode: target.Key, comment: reason);
        CancelOpen();
        MoveTo(target.Key, true);
        if (target.Type == "START")
        {
            returnedTo = target.Key;
            instance.Status = "RETURNED";
            return;
        }
        instance.Status = "RUNNING";
    }

    internal bool ApplyDeadline(long id)
    {
        var task = tasks.FirstOrDefault(t => t.Id == id);
        if (task == null) return false;
        var applied = false;
        Target(task).Apply(r => applied = r.Expire(id));
        return applied;
    }

    private bool Expire(long id)
    {
        var task = tasks.FirstOrDefault(t => t.Id == id && t.Status == "PENDING" && t.TimeoutAt == null && t.DueAt <= now);
        if (task == null || instance.Status != "RUNNING" || nodes[task.NodeKey].Sla is not { } sla) return false;
        task.TimeoutAt = now;
        touched.Add(task.Id);
        Record("TIMEOUT", task.NodeKey, task, task.AssigneeId);
        events.Add(("TIMEOUT", task.NodeKey, task.Id));
        if (sla.Action == "REMIND")
        {
            reminders.Add(task.Id);
            Record("REMIND", task.NodeKey, task, task.AssigneeId);
        }
        else if (sla.Action == "ESCALATE")
        {
            var recipient = sla.TargetUserId is long uid ? candidates.One(uid) : people.Manager(task.AssigneeId);
            Reassign(task, recipient, false);
            Record("ESCALATE", task.NodeKey, task, task.AssigneeId);
        }
        else
        {
            if (task.ClaimState == "OPEN") SetClaim(task, true);
            Record(sla.Action, task.NodeKey, task, task.AssigneeId);
            ResolveDecision(task, sla.Action == "AUTO_APPROVE");
        }
        return true;
    }

    internal string? BatchSkip(long id, int? version)
    {
        var task = Take(id, version, "APPROVE");
        var node = nodes[task.NodeKey];
        if (node.SignatureRequired == true) return ErrorCodes.OaSignatureRequired;
        return form.MissingRequired(node, data) ? ErrorCodes.OaFieldInvalid : null;
    }

    #endregion

    #region 子流程

    private (OaRuntimeService Child, Dictionary<string, JsonElement> Mapped) Child(OaNodeInput node)
    {
        var version = OaBindingService.Child(db, published, node);
        var initiator = db.Get<User>(instance.InitiatorId);
        if (initiator.Status != 1) throw new Fault(ErrorCodes.OaSubprocessInvalid);
        var custom = version.BindingMode == "CUSTOM_ROUTE";
        var row = OaBindingService.Create(version, initiator, instance.Title, custom ? instance.BusinessKey : null,
            custom ? instance.BusinessType : null);
        row.ParentInstanceId = instance.Id;
        row.ParentNodeKey = node.Key;
        var mapped = (node.SubProcess!.FieldMap ?? []).Where(p => data.ContainsKey(p.Value))
            .ToDictionary(p => p.Key, p => data[p.Value]);
        return (new(db, initiator, now, inbox, candidates, hooks, workflows, row, version), mapped);
    }

    private long? StartChild(OaNodeInput node)
    {
        var (runtime, mapped) = Child(node);
        runtime.Start(mapped, null);
        var row = runtime.Commit(false);
        Record("SUB_START", node.Key);
        if (node.SubProcess!.Mode == "ASYNC") return null;
        if (row.Status == "APPROVED")
        {
            Record("SUB_END", node.Key);
            return null;
        }
        return row.Id;
    }

    private OaRuntimeService Related(long instanceId)
    {
        var row = db.Get<OaInstance>(instanceId);
        return new(db, actor, now, inbox, candidates, hooks, workflows, row, db.Get<OaVersion>(row.ProcessVersionId));
    }

    // 只有仍在等待该次子实例的父节点才可被唤醒，异步子流程与旧批次均无权推进父单。
    private void NotifyParent()
    {
        var parent = Related(instance.ParentInstanceId!.Value);
        var key = instance.ParentNodeKey!;
        if (parent.instance.Status != "RUNNING" || parent.checkpoint.Find("child", instance.Id) is not { } bookmark ||
            bookmark.Metadata!["node"] != key) return;
        parent.ResumeAt(bookmark, run =>
        {
            run.completedChild = instance.Id;
            if (instance.Status == "APPROVED") run.Record("SUB_END", key);
            else
            {
                run.Record("SUB_REJECT", key);
                run.Finish("REJECTED");
            }
        });
        parent.Commit();
    }

    private void CancelChildren()
    {
        foreach (var id in checkpoint.References("child"))
        {
            var child = Related(id);
            if (child.instance.Status is not ("RUNNING" or "RETURNED")) continue;
            child.Apply(r => r.Finish("TERMINATED"));
            child.Commit(false);
        }
    }

    #endregion

    #region 路由预览

    private sealed record Vote(User User, User Receiver, string? Automatic);

    // 并行网关的兄弟分支不互为前驱，汇合后也只看各命中分支末端的审批结果。
    private HashSet<long> PreviousApprovers(string target)
    {
        HashSet<long> previous = [];
        string[] Walk(OaNodeInput[] sequence, string[] preceding)
        {
            foreach (var node in sequence)
            {
                if (node.Key == target)
                {
                    foreach (var key in preceding)
                        if (state.ApprovedBy.TryGetValue(key, out var ids)) previous.UnionWith(ids);
                    break;
                }
                if (node.Branches is { Length: > 0 } lanes)
                {
                    var input = preceding;
                    preceding = lanes.SelectMany(l => Walk(l.Nodes, input)).ToArray();
                }
                else preceding = node.Type == "APPROVAL" ? [node.Key] : [];
            }
            return preceding;
        }
        Walk(tree, []);
        return previous;
    }

    private Vote[] Plan(OaNodeInput node)
    {
        var seen = new HashSet<long>();
        var previous = node.SkipRepeated == true ? PreviousApprovers(node.Key) : [];
        List<Vote> votes = [];
        foreach (var user in people.Resolve(node))
        {
            var receiver = Receiver(user);
            if (receiver.Id == instance.InitiatorId && node.SelfPolicy == "MANAGER")
                receiver = Receiver(people.Manager(instance.InitiatorId));
            if (receiver.Id == instance.InitiatorId && node.SelfPolicy == "MANAGER" || !seen.Add(receiver.Id))
                throw new Fault(ErrorCodes.OaDelegateInvalid);
            var automatic = node.SelfPolicy == "AUTO_APPROVE" && receiver.Id == instance.InitiatorId
                ? "AUTO_APPROVE" : previous.Contains(receiver.Id) ? "AUTO_SKIP" : null;
            votes.Add(new(user, receiver, automatic));
        }
        return votes.ToArray();
    }

    private Dictionary<string, OaRouteStep>? preview;

    internal OaRouteStep[] Preview(Dictionary<string, JsonElement> values, Dictionary<string, long[]>? selections)
    {
        Prepare(values, selections);
        preview = [];
        StartWorkflow();
        // Elsa 可交错调度不同分支。响应沿设计器的层级顺序展示已经执行的活动，不能据表单重新选路。
        IEnumerable<OaRouteStep> Ordered(OaNodeInput[] sequence)
        {
            foreach (var node in sequence)
            {
                var step = preview[node.Key];
                if (!state.Branches.TryGetValue(node.Key, out var selected))
                {
                    yield return step;
                    continue;
                }
                yield return step with { Branches = selected.ToArray() };
                foreach (var lane in selected)
                    foreach (var child in Ordered(node.Branches![lane].Nodes))
                        yield return child;
            }
        }
        return Ordered(tree).ToArray();
    }

    // 预览运行同一张 Elsa 图，只采集活动的人员和路径，不创建业务行或等待书签。
    private bool PreviewStep(OaNodeInput node)
    {
        if (preview == null) return false;
        static OaPerson Person(User user) => new(user.Id, user.RealName);
        var votes = node.Type == "APPROVAL" ? Plan(node) : [];
        var peopleToCopy = node.Type == "CC" ? people.Resolve(node) : [];
        OaRouteStep[] children = [];
        if (node.Type == "SUB_PROCESS")
        {
            var (child, mapped) = Child(node);
            children = child.Preview(mapped, null);
        }
        OaPerson[] Receivers(string? action) =>
            votes.Where(v => v.Automatic == action).Select(v => Person(v.Receiver)).ToArray();
        preview.Add(node.Key, new(node.Key, node.Name, node.Type, node.Mode ?? node.SubProcess?.Mode,
            Receivers(null), peopleToCopy.Select(Person).ToArray(),
            Receivers("AUTO_APPROVE"), Receivers("AUTO_SKIP"), [], children));
        // 或签、比例签的实际同意人未知，预览不预先假定候选人全部同意。
        if (node.Type == "APPROVAL")
            state.ApprovedBy[node.Key] = votes.Where(v => v.Automatic != null || node.Mode is "AND" or "SEQ" ||
                votes.Length == 1).Select(v => v.Receiver.Id).ToArray();
        return true;
    }

    #endregion
}
