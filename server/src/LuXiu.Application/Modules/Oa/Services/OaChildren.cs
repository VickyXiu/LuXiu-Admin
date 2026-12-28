namespace LuXiu.Application;

internal sealed partial class OaRuntime
{
    private (OaRuntime Child, Dictionary<string, JsonElement> Mapped) Child(OaNodeInput node)
    {
        var version = OaBinding.Child(db, published, node);
        var initiator = db.Get<User>(instance.InitiatorId);
        if (initiator.Status != 1) throw new Fault(ErrorCodes.OaSubprocessInvalid);
        var custom = version.BindingMode == "CUSTOM_ROUTE";
        var row = OaBinding.Create(version, initiator, instance.Title, custom ? instance.BusinessKey : null,
            custom ? instance.BusinessType : null);
        row.ParentInstanceId = instance.Id;
        row.ParentNodeKey = node.Key;
        var mapped = (node.SubProcess!.FieldMap ?? []).Where(p => data.ContainsKey(p.Value))
            .ToDictionary(p => p.Key, p => data[p.Value]);
        return (new(db, initiator, now, inbox, candidates, hooks, row, version), mapped);
    }

    private bool StartChild(OaNodeInput node)
    {
        var (runtime, mapped) = Child(node);
        runtime.Start(mapped, null);
        var row = runtime.Commit(false);
        Record("SUB_START", node.Key);
        if (node.SubProcess!.Mode == "ASYNC") return false;
        if (row.Status == "APPROVED")
        {
            Record("SUB_END", node.Key);
            return false;
        }
        state.WaitingFor[node.Key] = row.Id;
        return true;
    }

    private OaRuntime Related(long instanceId)
    {
        var row = db.Get<OaInstance>(instanceId);
        return new(db, actor, now, inbox, candidates, hooks, row, db.Get<OaVersion>(row.ProcessVersionId));
    }

    // 只有仍在等待该次子实例的父节点才可被唤醒，异步子流程与旧批次均无权推进父单。
    private void NotifyParent()
    {
        var parent = Related(instance.ParentInstanceId!.Value);
        var key = instance.ParentNodeKey!;
        if (parent.instance.Status != "RUNNING" || parent.state.WaitingFor.GetValueOrDefault(key) != instance.Id) return;
        parent.state.WaitingFor.Remove(key);
        if (instance.Status == "APPROVED")
        {
            parent.Record("SUB_END", key);
            parent.state.Done.Add(key);
            parent.Advance();
        }
        else
        {
            parent.Record("SUB_REJECT", key);
            parent.Finish("REJECTED");
        }
        parent.Commit();
    }

    private void CancelChildren()
    {
        foreach (var id in state.WaitingFor.Values)
        {
            var child = Related(id);
            if (child.instance.Status is not ("RUNNING" or "RETURNED")) continue;
            child.Finish("TERMINATED");
            child.Commit(false);
        }
        state.WaitingFor.Clear();
    }
}
