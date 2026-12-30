namespace LuXiu.Application;

/// <summary>打印模板和发布快照。</summary>
public sealed partial class Templates(Access access, Reports reports, Users users,
    Organizations orgs, Notices notices, TenantFiles files, OaReader approvals, TimeProvider clock)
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
}
