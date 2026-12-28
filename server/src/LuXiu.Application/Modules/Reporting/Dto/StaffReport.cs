namespace LuXiu.Application;

/// <summary>当前有效的查询、导出与分组预算。</summary>
public record ReportLimits(int DefaultPageSize, int MaxPageSize, int MaxSourceRows, int MaxExportRows,
    int MaxDimensions, int QueryTimeoutMs);

/// <summary>动态字段描述，字段名保持稳定，标签按请求语言返回。</summary>
public record ReportField(string Key, string Label, bool Numeric);

/// <summary>按维度和列投影的报表，汇总基于分页前的全量授权结果。</summary>
public record StaffReport(string ScopeLabel, DateTime AsOfTime, Dictionary<string, object> Summary,
    List<Dictionary<string, object>> Rows, int Total, int Page, int PageSize, ReportField[] Columns);
