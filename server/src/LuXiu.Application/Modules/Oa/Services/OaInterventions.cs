namespace LuXiu.Application;

internal sealed partial class OaRuntime
{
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
}
