using System.Globalization;

namespace LuXiu.Application;

/// <summary>审批单和个人任务的权限边界与事务入口。</summary>
public sealed partial class OaProcesses(Access access, OaReader reader, TenantFiles files, OaCandidates candidates, OaHooks hooks, OaWorkflows workflows, Inbox inbox, Parameters parameters, Templates templates, TimeProvider clock)
{
    private Store Db => access.Current;
    private long Uid => access.User.Id;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    internal OaInstance Start(OaStartInput input) => Db.Atomic(() =>
    {
        var definition = OaDefinitions.Lock(Db, Present(input.DefinitionId));
        var version = OaDefinitions.Active(Db, definition);
        if (version.VersionNo != Present(input.ProcessVersion)) throw new Fault(ErrorCodes.OaDefinitionUnavailable);
        if (access.User.TenantId != Db.Owner) throw Fault.Denied();
        var row = OaBinding.Create(version, access.User, input.Title, input.BusinessKey, input.BusinessType);
        var runtime = new OaRuntime(Db, access.User, Now, inbox, candidates, hooks, workflows, row, version);
        runtime.Start(input.Data, input.Selections);
        return runtime.Commit();
    });

    internal OaRouteStep[] Preview(long id, OaPreviewInput input)
    {
        if (access.User.TenantId != Db.Owner) throw Fault.Denied();
        var version = OaDefinitions.Active(Db, Db.Get<OaDefinition>(id));
        if (version.VersionNo != Present(input.ProcessVersion)) throw new Fault(ErrorCodes.OaDefinitionUnavailable);
        var row = OaBinding.Create(version, access.User, version.Name, input.BusinessKey, input.BusinessType);
        var runtime = new OaRuntime(Db, access.User, Now, inbox, candidates, hooks, workflows, row, version);
        return runtime.Preview(input.Data, input.Selections);
    }

    private OaRuntime Runtime(long instanceId)
    {
        var row = Db.Get<OaInstance>(instanceId);
        return new(Db, access.User, Now, inbox, candidates, hooks, workflows, row, Db.Get<OaVersion>(row.ProcessVersionId));
    }

    private OaRuntime ForTask(long id)
    {
        var task = Db.Get<OaTask>(id);
        if (task.AssigneeId != Uid) throw Fault.Denied();
        return Runtime(task.InstanceId).Target(task);
    }

    private OaInstance Change(Func<OaRuntime> load, Action<OaRuntime> apply) => Db.Atomic(() =>
    {
        var runtime = load();
        runtime.Apply(apply);
        return runtime.Commit();
    });

    internal OaInstance Withdraw(long id, OaActionInput input) => Change(() => Runtime(id), r => r.Withdraw(input));
    internal OaInstance Resubmit(long id, OaResubmitInput input) => Change(() => Runtime(id), r => r.Resubmit(input));
    internal OaInstance Remind(long id, OaActionInput input) => Change(() => Runtime(id),
        r => r.Remind(input, int.Parse(parameters.Policy("oa.remind_seconds"), CultureInfo.InvariantCulture)));
    internal OaInstance Approve(long id, OaApproveInput input) =>
        Change(() => ForTask(id), r => r.Decide(id, input.Version, true, input.Comment, input.Data, files, input.AttachmentIds, input.SignatureFileId));
    internal OaInstance Reject(long id, OaRejectInput input) =>
        Change(() => ForTask(id), r => r.Decide(id, input.Version, false, input.Comment, null, files, input.AttachmentIds, input.SignatureFileId));
    internal OaInstance Assign(long id, OaAssignInput input, string action) =>
        Change(() => ForTask(id), r => r.Assign(id, input, action));
    internal OaInstance RemoveSigner(long id, OaRemoveSignInput input) => Change(() => ForTask(id), r => r.RemoveSigner(id, input));
    internal OaInstance SendCopies(long id, OaCcInput input) => Change(() => ForTask(id), r => r.SendCopies(id, input));
    internal OaReturnNode[] ReturnNodes(long id) => ForTask(id).ReturnNodes(id);
    internal OaInstance Return(long id, OaReturnInput input) => Change(() => ForTask(id), r => r.Return(id, input, files));

    internal Page<OaInstance> Applications(Query q, string? state, string? scope)
    {
        var monitor = reader.Monitoring(scope);
        var uid = Uid;
        q.SortOrder ??= "desc";
        return q.Read(Db.Rows<OaInstance>().IgnoreColumns(i => new { i.DataJson, i.StateJson })
            .WhereIF(!monitor, i => i.InitiatorId == uid)
            .WhereIF(!string.IsNullOrEmpty(state), i => i.Status == state)
            .WhereIF(q.Text.Length > 0, i => i.Title.Contains(q.Text) || i.SerialNo.Contains(q.Text) || i.ProcessName.Contains(q.Text)));
    }

    private Dictionary<long, OaInstance> Headers(long[] ids) =>
        ids.Length == 0 ? [] : Db.Rows<OaInstance>().IgnoreColumns(i => new { i.DataJson, i.StateJson })
            .Where(i => ids.Contains(i.Id)).ToList().ToDictionary(i => i.Id);

    internal Page<OaTaskItem> Tasks(Query q, string? state)
    {
        var uid = Uid;
        var tasks = Db.Rows<OaTask>().Where(t => t.AssigneeId == uid && t.ActivatedAt != null);
        if (state == "DONE") tasks = tasks.Where(t => t.Status == "APPROVED" || t.Status == "REJECTED" || t.Status == "RETURNED");
        else if (!string.IsNullOrEmpty(state)) tasks = tasks.Where(t => t.Status == state);
        if (q.Text.Length > 0)
        {
            var tenant = Db.Owner;
            var text = q.Text;
            tasks = tasks.Where(t => t.NodeName.Contains(text) || SqlFunc.Subqueryable<OaInstance>()
                .Where(i => i.TenantId == tenant && !i.IsDeleted && i.Id == t.InstanceId &&
                    (i.Title.Contains(text) || i.SerialNo.Contains(text) || i.InitiatorName.Contains(text))).Any());
        }
        q.SortOrder ??= "desc";
        var page = q.Read(tasks, "updatedAt");
        var instances = Headers(page.Items.Select(t => t.InstanceId).Distinct().ToArray());
        return new(page.Items.Select(t => new OaTaskItem(t, instances[t.InstanceId])).ToList(), page.Total, page.PageNumber, page.PageSize);
    }

    internal Page<OaCcItem> Copies(Query q, bool? unread)
    {
        var uid = Uid;
        q.SortOrder ??= "desc";
        var page = q.Read(Db.Rows<OaCc>().Where(c => c.RecipientId == uid)
            .WhereIF(unread == true, c => c.ReadAt == null).WhereIF(unread == false, c => c.ReadAt != null));
        OaReader.Names(Db, page.Items, []);
        var instances = Headers(page.Items.Select(c => c.InstanceId).Distinct().ToArray());
        return new(page.Items.Select(c => new OaCcItem(c, instances[c.InstanceId])).ToList(), page.Total, page.PageNumber, page.PageSize);
    }

    internal OaCc MarkRead(long id) => Db.Atomic(() =>
    {
        var cc = Db.Get<OaCc>(id);
        if (cc.RecipientId != Uid) throw Fault.Denied();
        if (cc.ReadAt == null)
        {
            cc.ReadAt = Now;
            Db.Save(cc, cc.Version);
            Db.Add(new OaRecord
            {
                InstanceId = cc.InstanceId, NodeKey = cc.NodeKey, Action = "CC_READ",
                OperatorId = Uid, OperatorName = access.User.RealName
            });
            inbox.ReadCopy(Db, cc);
        }
        OaReader.Names(Db, [cc], []);
        return cc;
    });

    internal OaInstanceDetail CopyDetail(long id)
    {
        var cc = Db.Get<OaCc>(id);
        return Detail(cc.InstanceId, null, id);
    }

    internal OaInstanceDetail TaskDetail(long id)
    {
        var task = Db.Get<OaTask>(id);
        return Detail(task.InstanceId, id, null);
    }

    internal OaInstanceDetail Detail(long id, long? taskId, long? ccId, string? scope = null) =>
        reader.Detail(id, taskId, ccId, scope);

    internal PrintRender Print(long id, long? taskId, long? ccId, string language)
    {
        var detail = Detail(id, taskId, ccId);
        var version = Db.Get<OaVersion>(detail.Instance.ProcessVersionId);
        if (version.PrintTemplateVersionId is not long printId) throw new Fault(ErrorCodes.OaPrintInvalid);
        return templates.RenderApproval(Db.Get<PrintTemplateVersion>(printId), detail, language);
    }

    internal Task<FileObject> Upload(long id, Microsoft.AspNetCore.Http.IFormFile file, CancellationToken cancellation)
    {
        var task = Db.Get<OaTask>(id);
        if (task.AssigneeId != Uid) throw Fault.Denied();
        if (task.Status != "PENDING" || task.ClaimState == "OPEN") throw new Fault(ErrorCodes.OaTaskClosed);
        return files.UploadApprovalEvidence(file, id, cancellation);
    }

    internal Task<(Stream Stream, string Name)> Evidence(long id, long fileId, string? scope, CancellationToken token)
    {
        var detail = Detail(id, null, null, scope);
        if (!detail.Records.Any(r => r.SignatureFileId == fileId || r.AttachmentIds.Contains(fileId))) throw Fault.Missing();
        return files.Open(Db, Db.Get<FileObject>(fileId), token);
    }
}
