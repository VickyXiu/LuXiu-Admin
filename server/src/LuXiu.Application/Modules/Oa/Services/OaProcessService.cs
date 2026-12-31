using System.Globalization;

namespace LuXiu.Application;

/// <summary>审批单和个人任务的权限边界与事务入口。</summary>
public sealed class OaProcessService(Access access, OaReadService reader, FileService files, OaCandidateService candidates, OaWebhookService hooks, OaWorkflowService workflows, InboxService inbox, ParameterService parameters, PrintTemplateService templates, TimeProvider clock)
{
    private Store Db => access.Current;
    private long Uid => access.User.Id;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    internal OaInstance Start(OaStartInput input) => Db.Atomic(() =>
    {
        var definition = OaDefinitionService.Lock(Db, Present(input.DefinitionId));
        var version = OaDefinitionService.Active(Db, definition);
        if (version.VersionNo != Present(input.ProcessVersion)) throw new Fault(ErrorCodes.OaDefinitionUnavailable);
        if (access.User.TenantId != Db.Owner) throw Fault.Denied();
        var row = OaBindingService.Create(version, access.User, input.Title, input.BusinessKey, input.BusinessType);
        var runtime = new OaRuntimeService(Db, access.User, Now, inbox, candidates, hooks, workflows, row, version);
        runtime.Start(input.Data, input.Selections);
        return runtime.Commit();
    });

    internal OaRouteStep[] Preview(long id, OaPreviewInput input)
    {
        if (access.User.TenantId != Db.Owner) throw Fault.Denied();
        var version = OaDefinitionService.Active(Db, Db.Get<OaDefinition>(id));
        if (version.VersionNo != Present(input.ProcessVersion)) throw new Fault(ErrorCodes.OaDefinitionUnavailable);
        var row = OaBindingService.Create(version, access.User, version.Name, input.BusinessKey, input.BusinessType);
        var runtime = new OaRuntimeService(Db, access.User, Now, inbox, candidates, hooks, workflows, row, version);
        return runtime.Preview(input.Data, input.Selections);
    }

    private OaRuntimeService Runtime(long instanceId)
    {
        var row = Db.Get<OaInstance>(instanceId);
        return new(Db, access.User, Now, inbox, candidates, hooks, workflows, row, Db.Get<OaVersion>(row.ProcessVersionId));
    }

    private OaRuntimeService ForTask(long id)
    {
        var task = Db.Get<OaTask>(id);
        if (task.AssigneeId != Uid) throw Fault.Denied();
        return Runtime(task.InstanceId).Target(task);
    }

    private OaInstance Change(Func<OaRuntimeService> load, Action<OaRuntimeService> apply) => Db.Atomic(() =>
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
        OaReadService.Names(Db, page.Items, []);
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
        OaReadService.Names(Db, [cc], []);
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

    #region 抄送与协作

    internal OaInstance Claim(long taskId, OaActionInput input, bool claim) =>
        Change(() => ForTask(taskId), r => r.Claim(taskId, input, claim));

    internal OaBatchResult[] Batch(OaBatchInput input)
    {
        if (input.Items is not { Length: >= 1 and <= 100 } || input.Items.Any(i => i?.TaskId is not > 0 || i.Version is not >= 0)
            || input.Items.Select(i => i.TaskId).Distinct().Count() != input.Items.Length)
            throw new Fault(ErrorCodes.OaBatchInvalid);
        var comment = Optional(input.Comment, 1000);
        return input.Items.Select(item =>
        {
            var id = item.TaskId!.Value;
            try
            {
                return Db.Atomic(() =>
                {
                    var runtime = ForTask(id);
                    if (runtime.BatchSkip(id, item.Version) is { } reason) return new OaBatchResult(id, "SKIPPED", reason);
                    runtime.Apply(r => r.Decide(id, item.Version, true, comment, null, files, null, null));
                    runtime.Commit();
                    return new OaBatchResult(id, "APPROVED", null);
                });
            }
            catch (Fault error) { return new OaBatchResult(id, "FAILED", error.Code); }
        }).ToArray();
    }

    internal OaInstance Force(long id, OaForceTransferInput input) => Db.Atomic(() =>
    {
        var runtime = Runtime(id);
        runtime.ApplyTransfer(input);
        return runtime.Commit();
    });

    internal OaInstance Terminate(long id, OaTerminateInput input) => Change(() => Runtime(id), r => r.Terminate(input));
    internal OaInstance Jump(long id, OaJumpInput input) => Change(() => Runtime(id), r => r.Jump(input));

    internal Page<OaComment> Comments(long id, Query q, string? scope)
    {
        Detail(id, null, null, scope);
        return q.Read(Db.Rows<OaComment>().Where(c => c.InstanceId == id));
    }

    internal OaComment Comment(long id, OaCommentInput input, string? scope) => Db.Atomic(() =>
    {
        var detail = Detail(id, null, null, scope);
        var mentions = input.MentionUserIds ?? [];
        var participants = detail.Tasks.Where(t => t.ActivatedAt.HasValue).Select(t => t.AssigneeId)
            .Concat(detail.Copies.Select(c => c.RecipientId)).Append(detail.Instance.InitiatorId).ToHashSet();
        if (mentions.Length > 50 || mentions.Distinct().Count() != mentions.Length || mentions.Any(uid => !participants.Contains(uid)))
            throw new Fault(ErrorCodes.OaMentionInvalid);
        var names = mentions.Length == 0 ? [] : Db.Rows<User>().Where(u => mentions.Contains(u.Id) && u.Status == 1)
            .Select(u => new { u.Id, u.RealName }).ToList().Select(u => new OaPerson(u.Id, u.RealName)).ToArray();
        if (names.Length != mentions.Length) throw new Fault(ErrorCodes.OaMentionInvalid);
        var row = Db.Add(new OaComment
        {
            InstanceId = id, Content = Required(input.Content, 2000), MentionsJson = OaFlowService.Write(names)
        });
        inbox.Mention(Db, detail.Instance, row, mentions);
        return row;
    });

    #endregion

    #region 流程台账

    private ISugarQueryable<OaInstance> Ledger(long? definitionId, DateTime? from, DateTime? to)
    {
        access.Require("oa.monitor");
        if (from >= to) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "to"));
        if (definitionId.HasValue) Db.Get<OaDefinition>(definitionId.Value);
        return Db.Rows<OaInstance>().WhereIF(definitionId.HasValue, i => i.DefinitionId == definitionId)
            .WhereIF(from.HasValue, i => i.CreatedAt >= from).WhereIF(to.HasValue, i => i.CreatedAt < to);
    }

    internal OaStatistics Statistics(long? definitionId, DateTime? from, DateTime? to)
    {
        int started = 0, approved = 0, rejected = 0, closed = 0;
        decimal ticks = 0;
        var ranks = new Dictionary<(long Def, string Key), OaTimeoutRank>();
        var query = Ledger(definitionId, from, to);
        long cursor = 0;
        while (true)
        {
            var rows = query.Clone().Where(i => i.Id > cursor).OrderBy(i => i.Id).Take(500)
                .Select(i => new { i.Id, i.DefinitionId, i.ProcessName, i.Status, i.CreatedAt, i.FinishedAt }).ToList();
            if (rows.Count == 0) break;
            foreach (var row in rows)
            {
                started++;
                if (row.Status == "APPROVED") approved++;
                if (row.Status == "REJECTED") rejected++;
                if (row.FinishedAt is DateTime end)
                {
                    ticks += Math.Max(0, (end - row.CreatedAt).Ticks);
                    closed++;
                }
            }
            var headers = rows.ToDictionary(i => i.Id);
            var ids = headers.Keys.ToArray();
            var due = Db.Rows<OaRecord>().Where(r => ids.Contains(r.InstanceId) && r.Action == "TIMEOUT")
                .Select(r => new { r.InstanceId, r.TaskId, r.NodeKey }).ToList();
            var names = due.Select(r => r.TaskId!.Value).Distinct().Chunk(500)
                .SelectMany(batch => Db.Rows<OaTask>().Where(t => batch.Contains(t.Id))
                    .Select(t => new { t.Id, t.NodeName }).ToList()).ToDictionary(t => t.Id, t => t.NodeName);
            foreach (var hit in due)
            {
                var row = headers[hit.InstanceId];
                var key = (row.DefinitionId, hit.NodeKey);
                var count = ranks.TryGetValue(key, out var rank) ? rank.Count : 0;
                ranks[key] = new(row.DefinitionId, row.ProcessName, hit.NodeKey, names[hit.TaskId!.Value], count + 1);
            }
            cursor = rows[^1].Id;
        }
        return new(started, approved, rejected, approved + rejected == 0 ? null : Math.Round(100m * approved / (approved + rejected), 2),
            closed == 0 ? null : Math.Round(ticks / TimeSpan.TicksPerHour / closed, 4),
            ranks.Values.OrderByDescending(r => r.Count).ThenBy(r => r.DefinitionId).ThenBy(r => r.NodeKey).ToArray());
    }

    internal FileContentResult Export(long definitionId, string? format, DateTime? from, DateTime? to, bool english)
    {
        var query = Ledger(definitionId, from, to);
        var rows = query.Clone().OrderBy(i => i.Id).Take(10001).Select(i => new { i.Id, i.ProcessVersionId }).ToList();
        if (rows.Count > 10000) throw new Fault(ErrorCodes.ExportLimit);
        var versions = rows.Select(i => i.ProcessVersionId).Distinct().ToList();
        if (versions.Count == 0)
        {
            var def = Db.Get<OaDefinition>(definitionId);
            if (def.PublishedVersion > 0)
            {
                var number = def.PublishedVersion;
                versions.Add(Db.Rows<OaVersion>().First(v => v.DefinitionId == definitionId && v.VersionNo == number).Id);
            }
        }
        var visible = new Dictionary<long, Dictionary<string, OaFormService.Field>>();
        var columns = new Dictionary<string, string>();
        foreach (var batch in versions.Chunk(100))
        {
            foreach (var snapshot in Db.Rows<OaVersion>().Where(v => batch.Contains(v.Id)).OrderBy(v => v.VersionNo).ToList())
            {
                var permissions = OaFormService.MonitorPermissions(OaFlowService.Read<OaNodeInput[]>(snapshot.NodesJson));
                var fields = OaFormService.Frozen(snapshot).Fields.Where(p => permissions.ContainsKey(p.Key)).ToDictionary();
                visible[snapshot.Id] = fields;
                foreach (var (key, field) in fields) columns[key] = field.Label;
            }
        }
        if (columns.Count > 1000) throw new Fault(ErrorCodes.ExportLimit);
        string[] headers = english
            ? ["Serial number", "Process", "Version", "Title", "Initiator", "Status", "Started at", "Finished at", .. columns.Values]
            : ["审批单号", "流程名称", "版本", "申请标题", "发起人", "状态", "发起时间", "办结时间", .. columns.Values];
        IEnumerable<object?[]> Values()
        {
            foreach (var batch in rows.Select(i => i.Id).Chunk(100))
            {
                var apps = query.Clone().Where(i => batch.Contains(i.Id)).OrderBy(i => i.Id).IgnoreColumns(i => i.StateJson)
                    .ToList().Select(i => (Row: i, Fields: visible[i.ProcessVersionId],
                        Data: OaFlowService.Read<Dictionary<string, JsonElement>>(i.DataJson))).ToList();
                var users = OaOutputService.Accounts(Db, apps.SelectMany(r => OaOutputService.UserIds(r.Fields.Values, r.Data)));
                foreach (var (row, fields, data) in apps)
                    yield return [row.SerialNo, row.ProcessName, row.ProcessVersion, row.Title, row.InitiatorName,
                        OaOutputService.Status(row.Status, english), row.CreatedAt, row.FinishedAt,
                        .. columns.Keys.Select(key => fields.TryGetValue(key, out var field)
                            ? OaOutputService.Value(field, data.GetValueOrDefault(key), english, users) : null)];
            }
        }
        return Workbooks.Export(format, "approvals", headers, Values());
    }

    #endregion
}
