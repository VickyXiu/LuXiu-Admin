using System.Text.RegularExpressions;
using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>将已保存的定义和本次查询合并为受限的字段计划，不接受表达式或查询文本。</summary>
internal sealed class ReportPlan
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string[] groups;
    private readonly Dictionary<string, ReportAggregate> measures = [];
    private readonly ReportSort? sort;
    internal readonly string[] Columns;
    internal readonly Dictionary<string, string> Filters = [];
    internal readonly string Source;
    internal bool Includes(string key) => Columns.Contains(key) || Filters.ContainsKey(key) ||
        groups.Contains(key) || measures.Values.Any(m => m.Field == key);
    private static Fault Invalid() => new(ErrorCodes.ReportDefinitionInvalid);

    internal ReportPlan(string source, string config, ReportQuery request, ReportLimits limits)
    {
        Source = source;
        ReportQuery saved;
        try { saved = JsonSerializer.Deserialize<ReportQuery>(config, Json) ?? throw Invalid(); }
        catch (JsonException) { throw Invalid(); }
        var fields = ReportFields.Keys(source);
        groups = request.GroupBy ?? request.Dimensions ?? saved.GroupBy ?? saved.Dimensions ?? [];
        if (groups.Length > limits.MaxDimensions || groups.Distinct().Count() != groups.Length ||
            groups.Any(k => !fields.Contains(k))) throw Invalid();
        var custom = request.Metrics != null || request.Aggregates != null;
        foreach (var key in request.Metrics ?? (custom ? null : saved.Metrics) ?? [])
        {
            if (key == null || key != "count" && (!fields.Contains(key) || !ReportFields.Numeric(key)) ||
                !measures.TryAdd(key, new(key == "count" ? "count" : key == "readRate" ? "ratio" : "sum", key))) throw Invalid();
        }
        foreach (var m in request.Aggregates ?? (custom ? null : saved.Aggregates) ?? [])
        {
            var fn = m?.Function?.ToLowerInvariant();
            if (m == null || fn is not ("count" or "min" or "max" or "avg" or "sum") ||
                (fn != "count" && (!fields.Contains(m.Field) || !ReportFields.Numeric(m.Field!))) ||
                (fn == "count" && m.Field is not (null or "*") && !fields.Contains(m.Field))) throw Invalid();
            var key = m.Alias ?? (fn == "count" ? fn : fn + "_" + m.Field);
            if (!Regex.IsMatch(key, @"\A[A-Za-z][A-Za-z0-9_]{0,63}\z") ||
                fields.Contains(key) && key != m.Field || !measures.TryAdd(key, m with { Function = fn })) throw Invalid();
        }
        if (groups.Length > 0 && measures.Count == 0) measures.Add("count", new("count"));
        var allowed = measures.Count == 0 ? fields : groups.Concat(measures.Keys).ToArray();
        Columns = request.Columns ?? saved.Columns ?? allowed;
        sort = request.Sort ?? saved.Sort;
        if (allowed.Length > 64 || allowed.Distinct().Count() != allowed.Length || Columns.Length == 0 ||
            Columns.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Columns.Length || Columns.Any(k => !allowed.Contains(k)) ||
            sort != null && (!allowed.Contains(sort.Key) || sort.Direction?.ToUpperInvariant() is not ("ASC" or "DESC"))) throw Invalid();
        foreach (var filter in (saved.Filters ?? []).Concat(request.Filters ?? []))
        {
            var k = filter.Key;
            if (!fields.Contains(k) && k != "keyword" && !(source == ReportDatasetSeed.Staff && k == "status")) throw Invalid();
            if (filter.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array) throw Invalid();
            var value = filter.Value.ToString().Trim();
            if (value.Length > 255) throw Invalid();
            if (k == "status" && source is "organization" or ReportDatasetSeed.Staff)
                value = value switch { "1" => "ENABLED", "2" => "DISABLED", "" or "ENABLED" or "DISABLED" => value, _ => throw Invalid() };
            if (k == "state" && value is not ("" or "READY" or "TRASHED") ||
                k == "status" && source == "notices" && value is not
                    ("" or "DRAFT" or "APPROVED" or "SCHEDULED" or "RECONFIRM" or "PUBLISHED" or "WITHDRAWN"))
                throw Invalid();
            if (value == "") Filters.Remove(k);
            else Filters[k] = value;
        }
    }

    internal ReportField[] Describe(bool english) =>
        Columns.Select(k => ReportFields.Describe(k, english, measures.ContainsKey(k))).ToArray();

    internal static decimal Rate(decimal read, decimal total) =>
        total == 0 ? 0 : Math.Round(100m * read / total, 2, MidpointRounding.AwayFromZero);

    private static decimal Value(ReportAggregate m, IEnumerable<Row> rows)
    {
        decimal Number(Row r) => Convert.ToDecimal(r[m.Field!]);
        return m.Function switch
        {
            "count" => rows.Count(),
            "sum" => rows.Sum(Number),
            "avg" => rows.Average(Number),
            "min" => rows.Min(Number),
            "max" => rows.Max(Number),
            "ratio" => Rate(rows.Sum(r => Convert.ToDecimal(r["readCount"])), rows.Sum(r => Convert.ToDecimal(r["recipientCount"]))),
            _ => throw Invalid()
        };
    }

    internal List<Row> Execute(List<Row> facts, Row summary)
    {
        IEnumerable<Row> result = facts;
        if (measures.Count != 0)
        {
            foreach (var (key, m) in measures) summary[key] = facts.Count == 0 ? 0m : Value(m, facts);
            if (groups.Length == 0 && facts.Count == 0)
                return [Columns.ToDictionary(k => k, k => summary[k])];
            // 使用有类型的数组编码分组，避免分隔符或同名字段造成组间碰撞。
            result = facts.GroupBy(r => JsonSerializer.Serialize(groups.Select(k => r[k]))).Select(group =>
            {
                var row = groups.ToDictionary(k => k, k => group.First()[k]);
                foreach (var (key, measure) in measures) row.Add(key, Value(measure, group));
                return row;
            });
        }
        if (sort != null) result = sort.Direction.Equals("ASC", StringComparison.OrdinalIgnoreCase)
            ? result.OrderBy(r => r[sort.Key]) : result.OrderByDescending(r => r[sort.Key]);
        return result.Select(r => Columns.ToDictionary(k => k, k => r[k])).ToList();
    }
}
