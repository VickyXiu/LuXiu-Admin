using System.Globalization;
using System.Net;
using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>打印模板和发布快照。</summary>
public sealed class PrintTemplateService(Access access, ReportService reports, UserService users,
    OrganizationService orgs, NoticeService notices, FileService files, OaReadService approvals, TimeProvider clock)
{
    private Store Store => access.Current;

    /// <summary>分页查询模板。</summary>
    public Page<PrintTemplate> List(Query q, string? category) => q.Read(Store.Rows<PrintTemplate>()
        .WhereIF(q.Text != "", x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text))
        .WhereIF(!string.IsNullOrWhiteSpace(category), x => x.Category == category)
        .WhereIF(q.Status.HasValue, x => x.Status == q.Status));

    /// <summary>保存模板布局。</summary>
    public PrintTemplate Save(long? id, PrintInput input)
    {
        var row = id.HasValue ? Store.Get<PrintTemplate>(id.Value) : new PrintTemplate();
        Active(row);
        if (input.Binding is { } binding)
        {
            if (!CanBind(binding)) throw Fault.Denied();
            row.BindingJson = JsonSerializer.Serialize(binding);
        }
        else if (input.BindingSpecified) row.BindingJson = null;
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Category = Optional(input.Category, 64);
        row.PaperSize = Required(input.PaperSize, 32);
        row.Orientation = PrintPolicy.Orientation(input.Orientation);
        row.LayoutJson = input.LayoutJson;
        PrintDocument.Validate(row.LayoutJson, Limits());
        row.Status = Status(input.Status);
        return id.HasValue ? Store.Save(row, input.Version) : Store.Add(row);
    }

    /// <summary>发布当前布局并生成快照。</summary>
    public PrintTemplate Publish(long id) => Store.Atomic(() =>
    {
        var row = Store.Get<PrintTemplate>(id);
        Active(row);
        PrintDocument.Validate(row.LayoutJson, Limits());
        if (row.Binding is { } binding && !CanBind(binding)) throw Fault.Denied();
        row.PublishedVersion++;
        Store.Save(row, row.Version);
        Store.Add(new PrintTemplateVersion { TemplateId = id, VersionNo = row.PublishedVersion,
            BindingJson = row.BindingJson, PageJson = JsonSerializer.Serialize(new PrintPage(row.Code, row.Name, row.PaperSize, row.Orientation)),
            LayoutJson = row.LayoutJson, PublishedAt = DateTime.UtcNow, PublishedByName = Store.Actor.Name });
        return row;
    });

    /// <summary>读取模板版本历史。</summary>
    public Page<PrintTemplateVersion> Versions(long id, Query q)
    {
        Store.Get<PrintTemplate>(id);
        q.SortOrder ??= "desc";
        return q.Read(Store.Rows<PrintTemplateVersion>().Where(v => v.TemplateId == id), "versionNo");
    }

    internal static void Active(PrintTemplate template)
    {
        if (template.RetiredAt != null) throw new Fault(ErrorCodes.PrintRetired);
    }

    /// <summary>永久停止该模板的编辑、发布与新打印。</summary>
    public PrintTemplate Retire(long id)
    {
        var row = Store.Get<PrintTemplate>(id);
        Active(row);
        row.RetiredAt = clock.GetUtcNow().UtcDateTime;
        row.Status = 2;
        return Store.Save(row, row.Version);
    }

    /// <summary>打印限制随全局或企业参数修改实时生效。</summary>
    public PrintLimits Limits() => new(reports.Limit("print.max_width"),
        reports.Limit("print.max_height"), reports.Limit("print.max_elements"),
        reports.Limit("print.max_text_length"), ["tenant.name", "actor.name", "system.date"]);

    /// <summary>仅列出具有业务读取权限的来源及可打印报表。</summary>
    public PrintSource[] Bindings(bool english) => BusinessSources(english).Concat(ApprovalSources(english)).ToArray();

    // 保存和发布只验证选中的数据源，避免每次都读取并反序列化所有已发布流程的表单和节点树。
    private bool CanBind(PrintBinding binding)
    {
        if (binding.Type != "oa")
            return binding.DefinitionId == null && BusinessSources(false)
                .Any(s => s.Type == binding.Type && s.ReportId == binding.ReportId);
        if (binding.ReportId != null || !access.Permissions.Contains("oa.instance.print")) return false;
        return binding.DefinitionId is not long id || CanListDefinitions && PublishedApprovals().Any(v => v.DefinitionId == id);
    }

    private IEnumerable<PrintSource> BusinessSources(bool english)
    {
        var sources = new[] { ("user", "账号", "Account"), ("org", "组织", "Organization"),
            ("notice", "公告", "Notice"), ("file", "文件", "File") };
        return sources.Where(s => access.Permissions.Contains(ReportFields.Permission(s.Item1)))
            .Select(s => new PrintSource(s.Item1, english ? s.Item3 : s.Item2, null,
                ReportFields.Keys(s.Item1).Select(k => ReportFields.Describe(k, english)).ToArray()))
            .Concat(reports.Printable(english));
    }

    internal PrintTemplate Detail(long id) => Store.Get<PrintTemplate>(id);

    internal bool Delete(long id)
    {
        var row = Detail(id);
        Active(row);
        row.Code = "deleted-" + id;
        Store.Remove(row);
        return true;
    }

    #region 业务记录选项

    /// <summary>按预览或正式打印的授权范围查询，仅投影选项所需字段，避免读取正文、表单和文件内容。</summary>
    public Page<PrintRecordOption> RecordOptions(long id, long? versionId, Query query)
    {
        var template = Store.Get<PrintTemplate>(id);
        Active(template);
        var binding = versionId.HasValue ? PublishedSnapshot(template, versionId).Binding : template.Binding;
        if (binding is null or { Type: "report" }) return query.Slice<PrintRecordOption>([]);
        if (binding.Type != "oa") access.Require(ReportFields.Permission(binding.Type));
        var text = query.Text;
        query.SortOrder ??= "desc";
        return binding.Type switch
        {
            "user" => Read(users.Visible()
                .WhereIF(text != "", u => u.RealName.Contains(text) || u.Account.Contains(text))
                .Select(u => new User { Id = u.Id, RealName = u.RealName, Account = u.Account }),
                u => $"{u.RealName} · {u.Account}"),
            "org" => Read(orgs.Visible()
                .WhereIF(text != "", o => o.Name.Contains(text) || o.Code.Contains(text))
                .Select(o => new Organization { Id = o.Id, Name = o.Name, Code = o.Code }),
                o => $"{o.Name} · {o.Code}"),
            "notice" => Read(notices.ManagedRows()
                .WhereIF(text != "", n => n.Title.Contains(text))
                .Select(n => new Notice { Id = n.Id, Title = n.Title }), n => n.Title),
            "file" => Read(files.Library(false)
                .WhereIF(text != "", f => f.OriginalName.Contains(text))
                .Select(f => new FileObject { Id = f.Id, OriginalName = f.OriginalName }), f => f.OriginalName),
            "oa" => Read(approvals.Printable(binding.DefinitionId)
                .WhereIF(text != "", i => i.Title.Contains(text) || i.InitiatorName.Contains(text) || i.ProcessName.Contains(text))
                .Select(i => new OaInstance { Id = i.Id, Title = i.Title, InitiatorName = i.InitiatorName, ProcessName = i.ProcessName }),
                i => $"{i.Title} · {i.ProcessName} · {i.InitiatorName}"),
            _ => throw Invalid()
        };

        Page<PrintRecordOption> Read<T>(ISugarQueryable<T> rows, Func<T, string> label) where T : EntityBase, new()
        {
            var page = query.Read(rows);
            return new(page.Items.Select(item => new PrintRecordOption(item.Id.ToString(CultureInfo.InvariantCulture), label(item))).ToList(),
                page.Total, page.PageNumber, page.PageSize);
        }
    }

    #endregion

    #region 打印渲染

    // 按当前草稿或发布快照解析授权数据。
    private Row Record(string source, long id)
    {
        access.Require(ReportFields.Permission(source));
        switch (source)
        {
            case "user":
                var u = users.Visible().First(u => u.Id == id) ?? throw Fault.Missing();
                var orgName = Store.Rows<Organization>().First(o => o.Id == u.OrgId)?.Name ?? "";
                return new() { ["id"] = id.ToString(), ["realName"] = u.RealName, ["account"] = u.Account,
                    ["orgId"] = u.OrgId.ToString(), ["orgName"] = orgName, ["status"] = u.Status, ["employeeStatus"] = u.EmployeeStatus };
            case "org":
                var org = orgs.Visible().First(o => o.Id == id) ?? throw Fault.Missing();
                return new() { ["id"] = id.ToString(), ["name"] = org.Name, ["code"] = org.Code,
                    ["parentId"] = org.ParentId.ToString(), ["status"] = org.Status };
            case "notice":
                var n = notices.Managed(id);
                return new() { ["id"] = id.ToString(), ["title"] = n.Title, ["content"] = n.LocalizedContent ?? n.Content,
                    ["priority"] = n.Priority, ["status"] = n.Status, ["noticeType"] = n.NoticeType };
            case "file":
                var f = files.Library(false).First(f => f.Id == id) ?? throw Fault.Missing();
                return new() { ["id"] = id.ToString(), ["originalName"] = f.OriginalName, ["storageBytes"] = f.SizeBytes,
                    ["state"] = f.TrashedAt == null ? "READY" : "TRASHED", ["contentType"] = f.ContentType, ["bizType"] = f.BizType };
            default: throw new Fault(ErrorCodes.PrintBindingInvalid);
        }
    }

    private string Image(long fileId)
    {
        access.Require("file.view");
        var file = files.PublicFile(fileId);
        if (!file.CanPreview || file.PreviewType?.StartsWith("image/", StringComparison.Ordinal) != true)
            throw new Fault(ErrorCodes.PrintBindingInvalid);
        if (file.SizeBytes > 4 * 1024 * 1024) throw new Fault(ErrorCodes.PrintBindingInvalid);
        using var stream = files.Download(fileId, CancellationToken.None, seek: true).GetAwaiter().GetResult().Stream;
        if (stream.Length > 4 * 1024 * 1024 || FilePreviewService.Detect(stream, file.OriginalName) != file.PreviewType)
            throw new Fault(ErrorCodes.PrintBindingInvalid);
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return $"data:{file.PreviewType};base64,{Convert.ToBase64String(data)}";
    }

    private static Fault Invalid() => new(ErrorCodes.PrintBindingInvalid);

    private sealed record Payload(Dictionary<string, object?> Data, ReportField[] Columns, int Total);

    private Payload Resolve(string layout, PrintBinding? binding, long? recordId, ReportQuery? query,
        string language, bool preview, Dictionary<string, JsonElement>? samples = null, OaInstanceDetail? approval = null)
    {
        var english = RequestLanguage.IsEnglish(language);
        var limits = Limits();
        var images = PrintDocument.Validate(layout, limits);
        var remaining = 8_000_000;
        string Encode(string value)
        {
            var text = WebUtility.HtmlEncode(value);
            if ((remaining -= text.Length) < 0) throw Invalid();
            return text;
        }
        ReportField[] columns = [];
        Func<string, object, object>? labels = null;
        object Display(string key, object value)
        {
            labels ??= reports.OutputLabels(samples is { Count: > 0 } ? null : columns, language);
            var result = labels(key, value);
            return result is string text ? Encode(text) : result;
        }
        Row Fields(Row row) => row.ToDictionary(p => p.Key, p => Display(p.Key, p.Value));
        var data = new Dictionary<string, object?>
        {
            ["tenant"] = new { name = Encode(access.Tenant.Name) },
            ["actor"] = new { name = Encode(access.User.RealName) },
            ["system"] = new { date = clock.GetUtcNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) }
        };
        var total = 0;
        if (approval != null)
        {
            columns = FillApproval(data, approval, english, Encode);
            total = 1;
        }
        else if (binding is { Type: "report", ReportId: long reportId })
        {
            if (recordId != null) throw Invalid();
            var result = reports.Query(reportId, query ?? new(), english);
            columns = result.Columns;
            total = result.Total;
            data["rows"] = result.Rows.Select(Fields).ToArray();
            data["summary"] = Fields(result.Summary);
            data["total"] = total;
        }
        else if (binding is { Type: "oa" })
        {
            if (query != null || !preview && !recordId.HasValue || samples is { Count: > 0 }) throw Invalid();
            access.Require("oa.instance.print");
            if (recordId.HasValue)
            {
                var detail = approvals.Detail(recordId.Value, null, null);
                if (binding.DefinitionId.HasValue && binding.DefinitionId != detail.Instance.DefinitionId) throw Invalid();
                columns = FillApproval(data, detail, english, Encode);
                total = 1;
            }
        }
        else if (binding != null)
        {
            if (query != null || !preview && recordId == null) throw Invalid();
            if (recordId is long id)
            {
                columns = ReportFields.Keys(binding.Type).Select(k => ReportFields.Describe(k, english)).ToArray();
                foreach (var pair in Fields(Record(binding.Type, id))) data.Add(pair.Key, pair.Value);
                total = 1;
            }
        }
        else if (recordId != null || query != null) throw Invalid();

        if (images.Count > 0)
        {
            var sources = new Dictionary<string, string>();
            foreach (var id in images)
            {
                var src = Image(id);
                if ((remaining -= src.Length) < 0) throw Invalid();
                sources.Add($"f{id}", src);
            }
            data["images"] = sources;
        }
        if (preview && samples != null)
        {
            var budget = 1_000_000;
            foreach (var (key, value) in samples)
            {
                if (!PrintDocument.SafeKey(key) || key == "images" ||
                    (budget -= key.Length + value.GetRawText().Length) < 0) throw Invalid();
                data[key] = Sample(value, key, 0);
            }
        }
        return new(data, columns, total);

        object? Sample(JsonElement node, string key, int depth)
        {
            if (depth > 10) throw Invalid();
            switch (node.ValueKind)
            {
                case JsonValueKind.Object:
                    var fields = new Dictionary<string, object?>();
                    foreach (var p in node.EnumerateObject())
                        if (!PrintDocument.SafeKey(p.Name) || !fields.TryAdd(p.Name, Sample(p.Value, p.Name, depth + 1))) throw Invalid();
                    return fields;
                case JsonValueKind.Array:
                    return node.EnumerateArray().Select(v => Sample(v, key, depth + 1)).ToArray();
                case JsonValueKind.String:
                    var text = node.GetString()!;
                    return text.Length <= limits.MaxTextLength ? Display(key, text) : throw Invalid();
                case JsonValueKind.Number when key == "status" && node.TryGetInt32(out var status):
                    return Display(key, status);
                default:
                    return node;
            }
        }
    }

    /// <summary>仅预览可提交临时布局和样例值，绑定由已保存的草稿决定。</summary>
    public PrintPreview Preview(long id, PreviewInput? input, string language)
    {
        var row = Store.Get<PrintTemplate>(id);
        Active(row);
        var layout = input?.LayoutJson ?? row.LayoutJson;
        var payload = Resolve(layout, row.Binding, input?.RecordId, input?.Query, language, true, input?.SampleData);
        return new(id, row.Code, row.Name, row.PaperSize, row.Orientation, row.PublishedVersion,
            layout, payload.Data, row.Binding, clock.GetUtcNow().UtcDateTime);
    }

    // OA 使用发布时冻结的页面和布局，数据只取当前参与人的可见字段，不执行布局原有的其他业务查询。
    internal PrintRender RenderApproval(PrintTemplateVersion snapshot, OaInstanceDetail detail, string language)
    {
        var page = JsonSerializer.Deserialize<PrintPage>(snapshot.PageJson ?? throw Invalid()) ?? throw Invalid();
        var payload = Resolve(snapshot.LayoutJson, null, null, null, language, false, approval: detail);
        return new(snapshot.TemplateId, snapshot.Id, snapshot.VersionNo, page.PaperSize, page.Orientation,
            snapshot.LayoutJson, payload.Data, snapshot.Binding, payload.Columns, payload.Total);
    }

    private PrintTemplateVersion PublishedSnapshot(PrintTemplate row, long? versionId)
    {
        if (row.Status != 1 || row.PublishedVersion == 0) throw new Fault(ErrorCodes.PrintNotPublished);
        return Store.Rows<PrintTemplateVersion>().Where(v => v.TemplateId == row.Id)
            .WhereIF(versionId.HasValue, v => v.Id == versionId)
            .WhereIF(!versionId.HasValue, v => v.VersionNo == row.PublishedVersion).First() ?? throw Fault.Missing();
    }

    /// <summary>正式打印仅使用已发布的布局、页面和绑定，按请求者当前权限读取业务数据。</summary>
    public PrintRender Render(long id, RenderInput input, string language)
    {
        var row = Store.Get<PrintTemplate>(id);
        Active(row);
        var snapshot = PublishedSnapshot(row, input.VersionId);
        var page = JsonSerializer.Deserialize<PrintPage>(snapshot.PageJson ?? throw Invalid()) ?? throw Invalid();
        var payload = Resolve(snapshot.LayoutJson, snapshot.Binding, input.RecordId, input.Query, language, false);
        return new(id, snapshot.Id, snapshot.VersionNo, page.PaperSize, page.Orientation, snapshot.LayoutJson,
            payload.Data, snapshot.Binding, payload.Columns, payload.Total);
    }

    #endregion

    #region 审批单打印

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
            var permissions = OaFormService.MonitorPermissions(OaFlowService.Read<OaNodeInput[]>(version.NodesJson));
            var fields = OaFormService.Frozen(version).Fields.Values.Where(f => permissions.ContainsKey(f.Key));
            yield return new("oa", $"{name} · {version.Name}", null, ApprovalColumns(fields, english), version.DefinitionId);
        }
    }

    private static ReportField[] ApprovalColumns(IEnumerable<OaFormService.Field> fields, bool english)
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
        var fields = detail.Fields.Select(item => item.Deserialize<OaFormService.Field>(JsonSerializerOptions.Web)!).ToArray();
        var users = OaOutputService.Accounts(Store, OaOutputService.UserIds(fields, detail.Data));
        var values = new Dictionary<string, object?>();
        foreach (var field in fields)
        {
            var value = OaOutputService.Value(field, detail.Data.GetValueOrDefault(field.Key), english, users);
            values.Add(field.Key, value is string str ? encode(str) : value);
        }
        static string? Time(DateTime? at) => at is DateTime utc
            ? ExpiryCalendar.ToShanghaiTime(utc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : null;
        data["form"] = values;
        data["process"] = new
        {
            serialNo = encode(row.SerialNo), title = encode(row.Title), processName = encode(row.ProcessName),
            initiatorName = encode(row.InitiatorName), status = OaOutputService.Status(row.Status, english),
            createdAt = Time(row.CreatedAt), finishedAt = Time(row.FinishedAt), row.ProcessVersion, row.FormVersion
        };
        var names = detail.FlowGraph.Nodes.ToDictionary(n => n.Key, n => n.Name);
        var fileIds = detail.Records.SelectMany(r => r.AttachmentIds).Distinct().ToArray();
        var attachments = fileIds.Chunk(500).SelectMany(batch => Store.Rows<FileObject>()
            .Where(f => batch.Contains(f.Id) && f.TrashedAt == null).Select(f => new { f.Id, f.OriginalName }).ToList())
            .ToDictionary(f => f.Id, f => f.OriginalName);
        data["records"] = detail.Records.Select(r => new
        {
            nodeName = encode(names[r.NodeKey]), operatorName = encode(r.OperatorName), action = OaOutputService.Action(r.Action, english),
            targetUserName = r.TargetUserName == null ? null : encode(r.TargetUserName), comment = encode(r.Comment),
            createdAt = Time(r.CreatedAt), r.SignatureFileId,
            signature = r.SignatureFileId is long fileId ? encode(OaEvidenceService.Signature(files, Store, r.OperatorId, fileId)) : null,
            attachments = encode(string.Join(", ", r.AttachmentIds.Where(attachments.ContainsKey).Select(id => attachments[id])))
        }).ToArray();
        return ApprovalColumns(fields, english);
    }

    #endregion
}
