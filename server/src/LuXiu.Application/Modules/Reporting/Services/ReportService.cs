using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>数据集授权、报表定义和来源权限。</summary>
public sealed class ReportService(Database db, Access access, UserService users, OrganizationService organizations,
    ParameterService settings, FileService files, DictionaryService dictionaries, LanguageService languages) : IMenuReports
{
    private Store Main => db.Context;
    private Store Current => access.Current;

    // 授权始终在当前域保存。内置数据集标识跨域稳定，删除授权必须带租户条件。
    private ISugarQueryable<ReportDatasetGrant> Grants() =>
        Main.Rows<ReportDatasetGrant>().Where(g => !g.IsDeleted && g.Enabled);

    // 内置定义可共享，授权名单及其显式清空标记只在保存名单的域内生效。
    private bool HasGrantList(ReportDataset row) => row.TenantId == Main.Owner && row.GrantConfigured;

    private void Populate(List<ReportDataset> rows)
    {
        access.Require("datasets.manage");
        var ids = rows.Select(d => d.Id).ToList();
        var grants = Grants().Where(g => ids.Contains(g.DatasetId)).ToList().ToLookup(g => g.DatasetId);
        foreach (var row in rows)
        {
            row.GrantConfigured = HasGrantList(row);
            row.GrantedTenantIds = grants[row.Id].Select(g => g.TenantId).Order().ToArray();
        }
    }

    private static ReportDataset Display(ReportDataset row, bool english)
    {
        if (english && row.BuiltIn && row.Code == ReportDatasetSeed.Staff)
        {
            if (row.Description == "按组织汇总可见账号与在职人员")
                row.Description = "Visible accounts and active employees by organization";
        }
        if (english && row.BuiltIn && ReportFields.Names.TryGetValue(row.Code, out var name) && row.Name == name.Zh)
            row.Name = name.En;
        return row;
    }

    /// <summary>查询数据集目录。</summary>
    public Page<ReportDataset> Catalog(Query q, bool english)
    {
        var page = q.Memory(Main.Effective<ReportDataset>().Where(d =>
            (q.Text == "" || d.Name.Contains(q.Text) || d.Code.Contains(q.Text)) &&
            (!q.Status.HasValue || d.Status == q.Status)), "id");
        Populate(page.Items);
        foreach (var row in page.Items)
        {
            row.SourceType = ReportFields.Source(row);
            Display(row, english);
        }
        return page;
    }

    /// <summary>获取数据集和授权信息。</summary>
    public ReportDataset Dataset(long id)
    {
        var row = Main.Setting<ReportDataset>(id);
        Populate([row]);
        return row;
    }

    /// <summary>保存数据集配置。</summary>
    public ReportDataset SaveDataset(long? id, DatasetInput input)
    {
        var row = id.HasValue ? Dataset(id.Value) : new ReportDataset();
        if (!id.HasValue && Main.Effective<ReportDataset>(d => d.Code == input.Code).Count > 0) throw Fault.Duplicate();
        if (row.BuiltIn && row.Code != input.Code) throw new Fault(ErrorCodes.DatasetProtected);
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.SourceType = Required(input.SourceType, 32);
        if (!ReportFields.Names.ContainsKey(row.SourceType)) throw new Fault(ErrorCodes.DatasetSourceUnsupported);
        if (row.BuiltIn && row.SourceType != row.Code) throw new Fault(ErrorCodes.DatasetProtected);
        row.Description = Optional(input.Description, 500);
        row.ColumnsJson = Documents.Validate(input.ColumnsJson ?? throw new Fault(ErrorCodes.FieldRequired, ("field", "columnsJson")), "columnsJson");
        row.Status = Status(input.Status);
        return Main.SaveSetting(row, input.Version);
    }

    /// <summary>删除可移除的数据集。</summary>
    public void DeleteDataset(long id) => Main.Atomic(() =>
    {
        var row = Dataset(id);
        if (row.BuiltIn) throw new Fault(ErrorCodes.DatasetProtected);
        row.Code = "deleted-" + row.Id;
        Main.Remove(row);
        return Main.Db.Deleteable<ReportDatasetGrant>().Where(g => g.DatasetId == id && g.TenantId == Main.Owner).ExecuteCommand();
    });

    /// <summary>更新数据集的租户授权。</summary>
    public ReportDataset Grant(long id, GrantInput input) => Main.Atomic(() =>
    {
        var row = Dataset(id);
        var ids = input.TenantIds.Distinct().Order().ToArray();
        if (ids.Any(t => t != Main.Owner))
            throw new Fault(ErrorCodes.DatasetGrantInvalid);
        if (row.GrantConfigured && ids.SequenceEqual(row.GrantedTenantIds)) return row;
        row.GrantConfigured = true;
        Main.SaveSetting(row, row.Version);
        var removed = row.GrantedTenantIds.Except(ids).ToArray();
        if (removed.Length > 0)
            Main.Db.Deleteable<ReportDatasetGrant>().Where(g => g.DatasetId == id && removed.Contains(g.TenantId)).ExecuteCommand();
        foreach (var tenant in ids.Except(row.GrantedTenantIds))
        {
            var grant = new ReportDatasetGrant { Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = tenant, DatasetId = id,
                Enabled = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            Main.Actor.StampCreation(grant);
            Main.Db.Insertable(grant).ExecuteCommand();
        }
        row.GrantedTenantIds = ids;
        return row;
    });

    /// <summary>撤销企业对内置数据集的覆盖及本地授权限制。</summary>
    public ReportDataset ResetDataset(long id) => Main.Atomic(() =>
    {
        Main.Reset(Dataset(id));
        var tenant = Main.Owner;
        Main.Db.Deleteable<ReportDatasetGrant>().Where(g => g.DatasetId == id && g.TenantId == tenant).ExecuteCommand();
        return Dataset(id);
    });

    private IEnumerable<ReportDataset> Available()
    {
        var tenant = access.Tenant.Id;
        var ids = Grants().Where(g => g.TenantId == tenant).Select(g => g.DatasetId).ToList();
        var sources = ReportFields.Names.Keys
            .Where(k => access.Permissions.Contains(ReportFields.Permission(k))).ToArray();
        return Main.Effective<ReportDataset>().Where(d => d.Status == 1 &&
            (!HasGrantList(d) || ids.Contains(d.Id)) &&
            (d.BuiltIn && sources.Contains(d.Code) || !d.BuiltIn && sources.Contains(d.SourceType.ToLower())));
    }

    private ReportDataset Check(long id) => Available().FirstOrDefault(d => d.Id == id)
        ?? throw new Fault(ErrorCodes.DatasetUnavailable);

    /// <summary>支持的报表来源和字段，不包含租户数据集、授权或组织信息。</summary>
    public static ReportSourceOption[] Sources(bool english) => ReportFields.Names
        .Select(pair => new ReportSourceOption(pair.Key, english ? pair.Value.En : pair.Value.Zh,
            ReportFields.Keys(pair.Key).Select(k => ReportFields.Describe(k, english)).ToArray())).ToArray();

    /// <summary>获取可见数据集、组织与来源。</summary>
    public ReportOptions Options(string language)
    {
        var english = RequestLanguage.IsEnglish(language);
        var sources = Sources(english);
        var fields = sources.ToDictionary(s => s.Value, s => s.Fields);
        var available = Available().OrderBy(d => d.Id).ToList();
        var codes = available.Select(ReportFields.Source).Distinct()
            .SelectMany(source => ReportFields.FilterKeys(source).Select(key => ReportFields.FilterDictionary(source, key)))
            .OfType<string>().Distinct().ToArray();
        var catalog = codes.Length == 0 ? new Dictionary<string, DictItem[]>() : dictionaries.Localized(language, codes);
        var datasets = available.Select(d => Display(d, english)).Select(d =>
        {
            var source = ReportFields.Source(d);
            return new DatasetOption(d.Id, d.Code, d.Name, d.Description, source, fields[source],
                ReportFields.Metrics(source), ReportFields.Filters(source, english, catalog));
        }).ToList();
        return new(datasets, organizations.Visible("report.view").OrderBy(o => o.SortNo).ToList()
            .Select(o => new ReportOrg(o.Id, o.ParentId, o.Name)).ToList(), sources);
    }

    /// <summary>分页查询报表定义。</summary>
    public Page<ReportDefinition> List(Query q)
    {
        var ids = Available().Select(d => d.Id).ToList();
        return q.Read(Current.Rows<ReportDefinition>().Where(r => ids.Contains(r.DatasetId))
            .WhereIF(q.Text != "", r => r.Name.Contains(q.Text) || r.Code.Contains(q.Text))
            .WhereIF(q.Status.HasValue, r => r.Status == q.Status));
    }

    /// <summary>复用报表列表的数据集授权与来源权限，只投影工作台需要的字段。</summary>
    internal List<QuickReport> EnabledReports(bool english)
    {
        var datasets = Available().Select(d => new ReportDataset
            { Id = d.Id, Code = d.Code, BuiltIn = d.BuiltIn, Description = d.Description })
            .ToList().ToDictionary(d => d.Id, d => Display(d, english).Description);
        var ids = datasets.Keys.ToArray();
        if (ids.Length == 0) return [];
        return Current.Rows<ReportDefinition>().Where(r => r.Status == 1 && ids.Contains(r.DatasetId))
            .OrderByDescending(r => r.UpdatedAt).OrderByDescending(r => r.Id)
            .Select(r => new { r.Id, r.Code, r.Name, r.DatasetId }).ToList()
            .Select(r => new QuickReport(r.Id, r.Code, r.Name, datasets[r.DatasetId])).ToList();
    }

    /// <summary>读取报表定义。</summary>
    public ReportDefinition Get(long id)
    {
        var row = Current.Get<ReportDefinition>(id);
        Check(row.DatasetId);
        return row;
    }

    /// <summary>校验并保存报表。</summary>
    public ReportDefinition Save(long? id, ReportInput input)
    {
        var row = id.HasValue ? Get(id.Value) : new ReportDefinition();
        var dataset = Check(input.DatasetId);
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Status = Status(input.Status);
        row.DatasetId = input.DatasetId;
        row.ConfigJson = Documents.Validate(input.ConfigJson ?? throw new Fault(ErrorCodes.FieldRequired, ("field", "configJson")), "configJson");
        _ = new ReportPlan(ReportFields.Source(dataset), row.ConfigJson, new(), Limits());
        return id.HasValue ? Current.Save(row, input.Version) : Current.Add(row);
    }

    HashSet<long> IMenuReports.AvailableReports()
    {
        var datasets = Available().Select(d => d.Id).ToList();
        return Current.Rows<ReportDefinition>().Where(r => r.Status == 1 && datasets.Contains(r.DatasetId))
            .Select(r => r.Id).ToList().ToHashSet();
    }

    /// <summary>授权候选与当前企业数据域一致，宿主不映射为企业。</summary>
    public List<DatasetTenant> DatasetTenants() => access.Tenant is Tenant t
        ? [new DatasetTenant(t.Id, t.Code, t.Name, t.Status)] : [];

    /// <summary>获取编辑所需的来源标识，不改写持久化的内置定义。</summary>
    public ReportDataset DatasetDetail(long id)
    {
        var row = Dataset(id);
        row.SourceType = ReportFields.Source(row);
        return row;
    }

    internal bool Delete(long id)
    {
        var row = Get(id);
        row.Code = "deleted-" + id;
        Current.Remove(row);
        return true;
    }

    #region 报表执行

    // 查询、导出与业务打印共享已授权数据集、动态字段计划和预算。
    internal int Limit(string code) => settings.Limit(code);

    /// <summary>解析全局和企业策略，并以全局预算为上限。</summary>
    public ReportLimits Limits()
    {
        var source = Limit("report.max_source_rows");
        var export = Math.Min(source, Limit("report.max_export_rows"));
        var page = Math.Min(export, Limit("report.max_page_size"));
        return new(Math.Min(page, Limit("report.default_page_size")), page, source, export,
            Limit("report.max_dimensions"), Limit("report.query_timeout_ms"));
    }

    internal PrintSource[] Printable(bool english)
    {
        if (!access.Permissions.Contains("report.view")) return [];
        var sources = Available().ToList().ToDictionary(d => d.Id, ReportFields.Source);
        var limits = Limits();
        var list = new List<PrintSource>();
        foreach (var report in Current.Rows<ReportDefinition>().Where(d => d.Status == 1).ToList())
        {
            if (!sources.TryGetValue(report.DatasetId, out var source)) continue;
            try
            {
                var plan = new ReportPlan(source, report.ConfigJson, new(), limits);
                list.Add(new("report", report.Name, report.Id, plan.Describe(english)));
            }
            catch (Fault) { /* 超出当前预算或无效的历史定义不可用于新绑定。 */ }
        }
        return list.ToArray();
    }

    /// <summary>在分页前计算完整汇总。</summary>
    public StaffReport Query(long id, ReportQuery input, bool english) => Execute(id, input, english, false);

    /// <summary>复用完整查询计划，导出不受当前页码影响。</summary>
    public FileContentResult Export(long id, ReportQuery input, string language, string? format)
    {
        var result = Execute(id, input, RequestLanguage.IsEnglish(language), true);
        var headers = result.Columns.Select(c => c.Label).ToArray();
        if (headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Length)
            headers = result.Columns.Select(c => c.Key).ToArray();
        var labels = OutputLabels(result.Columns, language);
        return Workbooks.Export(format ?? input.Format, "report", headers,
            result.Rows.Select(row => result.Columns.Select(c => labels(c.Key, row[c.Key])).ToArray()));
    }

    internal Func<string, object, object> OutputLabels(ReportField[]? columns, string language) =>
        new OutputLabels(dictionaries, languages, language, columns?.Where(c => !c.Numeric).Select(c => c.Key)).Cell;

    private StaffReport Execute(long id, ReportQuery input, bool english, bool export)
    {
        access.Require("report.view");
        var report = Current.Get<ReportDefinition>(id);
        var source = ReportFields.Source(Check(report.DatasetId));
        access.Require(ReportFields.Permission(source));
        if (report.Status != 1) throw new Fault(ErrorCodes.ReportDisabled);
        var limits = Limits();
        var plan = new ReportPlan(source, report.ConfigJson, input, limits);
        var query = new Query { Page = input.Page };
        query.ConfigureSize(input.PageSize ?? limits.DefaultPageSize, limits.MaxPageSize);
        if (!export && input.Page > 0 && query.PageSize > 0 && (long)(input.Page - 1) * query.PageSize > int.MaxValue)
            throw new Fault(ErrorCodes.PageInvalid, ("min", 1), ("max", int.MaxValue / query.PageSize + 1));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var ado = Current.Db.Ado;
        var previous = ado.CommandTimeOut;
        void CheckTime()
        {
            if (timer.ElapsedMilliseconds > limits.QueryTimeoutMs) throw new Fault(ErrorCodes.ReportBudget);
        }
        try
        {
            ado.CommandTimeOut = (int)Math.Ceiling(limits.QueryTimeoutMs / 1000d);
            var summary = new Row();
            var facts = new ReportFactService(access, users, files, settings, limits.MaxSourceRows, CheckTime)
                .Read(plan, summary, english);
            CheckTime();
            summary["sourceCount"] = facts.Count;
            var rows = plan.Execute(facts, summary);
            if (export && rows.Count > limits.MaxExportRows) throw new Fault(ErrorCodes.ReportBudget);
            CheckTime();
            var page = export ? new Page<Row>(rows, rows.Count, 1, rows.Count) : query.Slice(rows);
            var all = access.VisibleOrgs("report.view") == null && access.VisibleOrgs(ReportFields.Permission(source)) == null;
            return new(english ? all ? "All organizations" : "Authorized scope" : all ? "全部组织" : "授权范围",
                DateTime.UtcNow, summary, page.Items, page.Total, page.PageNumber, page.PageSize, plan.Describe(english));
        }
        catch (Exception e) when (e is TimeoutException || e is not Fault && timer.ElapsedMilliseconds > limits.QueryTimeoutMs)
        {
            throw new Fault(ErrorCodes.ReportBudget);
        }
        finally { ado.CommandTimeOut = previous; }
    }

    #endregion
}
