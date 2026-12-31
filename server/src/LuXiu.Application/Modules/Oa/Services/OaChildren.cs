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

    private OaRuntime Related(long instanceId)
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
}
