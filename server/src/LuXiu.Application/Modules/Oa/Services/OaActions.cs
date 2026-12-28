namespace LuXiu.Application;

internal sealed partial class OaRuntime
{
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
        TenantFiles files, long[]? attachments, long? signatureId)
    {
        var action = approve ? "APPROVE" : "REJECT";
        var task = Take(id, version, action);
        if (approve) ApplyData(nodes[task.NodeKey], changes);
        Record(action, task.NodeKey, task, comment: comment);
        Attach(files, task, attachments, signatureId);
        ResolveDecision(task, approve);
    }

    private void Attach(TenantFiles files, OaTask task, long[]? attachments, long? signatureId)
    {
        OaEvidence.Check(db, files, actor.Id, task.Id, attachments, signatureId, nodes[task.NodeKey].SignatureRequired == true);
        records[^1].AttachmentIdsJson = attachments is { Length: > 0 } ? OaFlow.Write(attachments) : null;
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
        if (OaFlow.Passed(node.Mode!, node.Ratio, yes, voters.Length))
        {
            foreach (var other in tasks.Where(t => t.BatchId == task.BatchId && t.FinishedAt == null)) EndTask(other, "CANCELLED");
            state.Active.Remove(node.Key);
            state.Done.Add(node.Key);
            state.Reviewed.Add(node.Key);
            state.ApprovedBy[node.Key] = voters.Where(t => t.Status == "APPROVED").Select(t => t.AssigneeId).ToArray();
            Advance();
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
                var lane = node.Branches?.FirstOrDefault(b => OaFlow.Flatten(b.Nodes).Any(n => n.Key == target));
                if (lane != null)
                {
                    ancestors.Add(node.Key);
                    Walk(lane.Nodes);
                    return;
                }
                before.UnionWith(OaFlow.Flatten([node]).Select(n => n.Key));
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

    internal void Return(long id, OaReturnInput input, TenantFiles files)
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
            Advance();
        }
    }

    private void CancelOpen()
    {
        foreach (var other in tasks.Where(t => t.FinishedAt == null)) EndTask(other, "CANCELLED");
        state.Active.Clear();
        CancelChildren();
    }

    // 普通退回沿用原分支。管理跳转只走包含目标的分支，不伪造被跳过节点的通过记录。
    private void MoveTo(string key, bool direct)
    {
        var before = Predecessors(key, out var enclosing);
        state.Done.IntersectWith(before);
        state.Reviewed.IntersectWith(before);
        state.Bypassed.IntersectWith(before);
        foreach (var old in state.ApprovedBy.Keys.Where(k => !before.Contains(k)).ToArray())
            state.ApprovedBy.Remove(old);
        foreach (var old in state.Choices.Keys.Where(k => !before.Contains(k) && !enclosing.Contains(k)).ToArray())
            state.Choices.Remove(old);
        foreach (var old in state.Lanes.Keys.Where(k => !before.Contains(k) && !enclosing.Contains(k)).ToArray())
            state.Lanes.Remove(old);
        if (!direct) return;
        state.Bypassed.UnionWith(before.Except(state.Done));
        foreach (var parent in enclosing)
        {
            var gateway = nodes[parent];
            var index = Array.FindIndex(gateway.Branches!, b => OaFlow.Flatten(b.Nodes).Any(n => n.Key == key));
            if (gateway.Type == "CONDITION") state.Choices[parent] = index;
            else state.Lanes[parent] = [index];
        }
    }
}
