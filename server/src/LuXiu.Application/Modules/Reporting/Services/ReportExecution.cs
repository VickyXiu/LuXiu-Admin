using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>查询、导出与业务打印共享已授权数据集、动态字段计划和预算。</summary>
public sealed partial class Reports
{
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
            var facts = new ReportFacts(access, users, files, settings, limits.MaxSourceRows, CheckTime)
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
}
