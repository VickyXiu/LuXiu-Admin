using System.Globalization;

namespace LuXiu.Application;

public sealed partial class Templates
{
    private bool CanListDefinitions => access.Permissions.Overlaps(["oa.definition.view", "oa.definition.manage"]);

    private ISugarQueryable<OaVersion> PublishedApprovals()
    {
        var tenant = Store.Owner;
        return Store.Rows<OaVersion>().Where(v => SqlFunc.Subqueryable<OaDefinition>()
            .Where(d => d.TenantId == tenant && !d.IsDeleted && d.Id == v.DefinitionId &&
                d.Status == 1 && d.PublishedVersion == v.VersionNo).Any());
    }

    // 设计器没有参与节点上下文，仅给出所有节点都可读的字段。打印时按实际查看人重新计算。
    private IEnumerable<PrintSource> ApprovalSources(bool english)
    {
        if (!access.Permissions.Contains("oa.instance.print")) yield break;
        var name = english ? "OA approval form" : "OA 通用审批单";
        yield return new("oa", name, null, ApprovalColumns([], english));
        if (!CanListDefinitions) yield break;
        var versions = PublishedApprovals().OrderBy(v => v.Name)
            .Select(v => new OaVersion { Name = v.Name, DefinitionId = v.DefinitionId, NodesJson = v.NodesJson,
                FormJson = v.FormJson, BindingMode = v.BindingMode }).ToList();
        foreach (var version in versions)
        {
            var permissions = OaForm.MonitorPermissions(OaFlow.Read<OaNodeInput[]>(version.NodesJson));
            var fields = OaForm.Frozen(version).Fields.Values.Where(f => permissions.ContainsKey(f.Key));
            yield return new("oa", $"{name} · {version.Name}", null, ApprovalColumns(fields, english), version.DefinitionId);
        }
    }

    private static ReportField[] ApprovalColumns(IEnumerable<OaForm.Field> fields, bool english)
    {
        ReportField Column(string key, string zh, string en) => new(key, english ? en : zh, false);
        return
        [
            Column("process.serialNo", "审批单号", "Serial number"), Column("process.title", "申请标题", "Title"),
            Column("process.processName", "流程名称", "Process"), Column("process.initiatorName", "发起人", "Initiator"),
            Column("process.status", "状态", "Status"), Column("process.createdAt", "发起时间", "Started at"),
            Column("process.finishedAt", "办结时间", "Finished at"),
            Column("process.processVersion", "流程版本", "Process version"), Column("process.formVersion", "表单版本", "Form version"),
            .. fields.Select(f => new ReportField($"form.{f.Key}", f.Label, f.Kind == "integer")),
            Column("records", "审批轨迹", "Approval history"), Column("records.nodeName", "节点", "Step"),
            Column("records.operatorName", "操作人", "Operator"), Column("records.action", "动作", "Action"),
            Column("records.targetUserName", "接收人", "Recipient"), Column("records.comment", "意见", "Comment"),
            Column("records.createdAt", "办理时间", "Processed at"), Column("records.signature", "手写签名", "Signature"),
            Column("records.attachments", "佐证附件", "Attachments")
        ];
    }

    private ReportField[] FillApproval(Dictionary<string, object?> data, OaInstanceDetail detail, bool english, Func<string, string> encode)
    {
        var row = detail.Instance;
        var fields = detail.Fields.Select(item => item.Deserialize<OaForm.Field>(JsonSerializerOptions.Web)!).ToArray();
        var users = OaOutput.Accounts(Store, OaOutput.UserIds(fields, detail.Data));
        var values = new Dictionary<string, object?>();
        foreach (var field in fields)
        {
            var value = OaOutput.Value(field, detail.Data.GetValueOrDefault(field.Key), english, users);
            values.Add(field.Key, value is string str ? encode(str) : value);
        }
        static string? Time(DateTime? at) => at is DateTime utc
            ? ExpiryCalendar.ToShanghaiTime(utc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : null;
        data["form"] = values;
        data["process"] = new
        {
            serialNo = encode(row.SerialNo), title = encode(row.Title), processName = encode(row.ProcessName),
            initiatorName = encode(row.InitiatorName), status = OaOutput.Status(row.Status, english),
            createdAt = Time(row.CreatedAt), finishedAt = Time(row.FinishedAt), row.ProcessVersion, row.FormVersion
        };
        var names = detail.FlowGraph.Nodes.ToDictionary(n => n.Key, n => n.Name);
        var fileIds = detail.Records.SelectMany(r => r.AttachmentIds).Distinct().ToArray();
        var attachments = fileIds.Chunk(500).SelectMany(batch => Store.Rows<FileObject>()
            .Where(f => batch.Contains(f.Id) && f.TrashedAt == null).Select(f => new { f.Id, f.OriginalName }).ToList())
            .ToDictionary(f => f.Id, f => f.OriginalName);
        data["records"] = detail.Records.Select(r => new
        {
            nodeName = encode(names[r.NodeKey]), operatorName = encode(r.OperatorName), action = OaOutput.Action(r.Action, english),
            targetUserName = r.TargetUserName == null ? null : encode(r.TargetUserName), comment = encode(r.Comment),
            createdAt = Time(r.CreatedAt), r.SignatureFileId,
            signature = r.SignatureFileId is long fileId ? encode(OaEvidence.Signature(files, Store, r.OperatorId, fileId)) : null,
            attachments = encode(string.Join(", ", r.AttachmentIds.Where(attachments.ContainsKey).Select(id => attachments[id])))
        }).ToArray();
        return ApprovalColumns(fields, english);
    }
}
