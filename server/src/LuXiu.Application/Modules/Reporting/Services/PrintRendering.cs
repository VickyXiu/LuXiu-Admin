using System.Net;
using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>按当前草稿或发布快照解析授权数据。</summary>
public sealed partial class Templates
{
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
        if (stream.Length > 4 * 1024 * 1024 || FilePreviews.Detect(stream, file.OriginalName) != file.PreviewType)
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
}
