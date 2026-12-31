using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>报表数据源与展示配置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="DatasetId">数据集标识。</param>
/// <param name="ConfigJson">报表配置的JSON字符串。</param>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record ReportInput(string Code, string Name, long DatasetId, [Required] string? ConfigJson = null, [Required] int? Status = null, int? Version = null);

/// <summary>按输出字段升序或降序排列。</summary>
public record ReportSort(string Key, string Direction);

/// <summary>字段聚合，函数支持 count、sum、avg、min 和 max。</summary>
public record ReportAggregate(string Function, string? Field = null, string? Alias = null);

/// <summary>报表筛选和分页参数。</summary>
/// <param name="Filters">查询筛选条件。</param>
/// <param name="Page">页码，从1开始。</param>
/// <param name="PageSize">每页记录数。</param>
/// <param name="Format">导出格式，默认 xlsx。</param>
/// <param name="GroupBy">分组字段。</param>
/// <param name="Columns">按展示顺序选择结果列。</param>
/// <param name="Aggregates">聚合表达式清单。</param>
/// <param name="Sort">排序方式。</param>
/// <param name="Metrics">内置指标。</param>
public record ReportQuery(Dictionary<string, JsonElement>? Filters = null, int Page = 1, int? PageSize = null, string? Format = null,
    string[]? GroupBy = null, string[]? Columns = null, ReportAggregate[]? Aggregates = null,
    ReportSort? Sort = null, string[]? Metrics = null);

/// <summary>数据集授权的租户候选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Status">状态。</param>
public record DatasetTenant(long Id, string Code, string Name, int Status);

/// <summary>可用数据集选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Description">说明。</param>
/// <param name="SourceType">执行器编码。</param>
/// <param name="Fields">允许选择的字段。</param>
/// <param name="Metrics">可选内置汇总指标。</param>
/// <param name="Filters">允许查询的字段及其候选项。</param>
public record DatasetOption(long Id, string Code, string Name, string Description, string SourceType, ReportField[] Fields, string[] Metrics, ReportFilter[] Filters);

/// <summary>筛选字段，Options 为空时由客户端使用文本或组织选择。</summary>
public record ReportFilter(string Key, string Label, ReportFilterOption[]? Options);

/// <summary>筛选选项的值与本地化名称。</summary>
public record ReportFilterOption(string Value, string Label);

/// <summary>数据集来源及可选字段。</summary>
/// <param name="Value">数据来源编码。</param>
/// <param name="Label">当前请求语言的数据来源名称。</param>
/// <param name="Fields">此来源支持的字段，按定义顺序返回。</param>
public record ReportSourceOption([property: Required] string Value, [property: Required] string Label,
    [property: Required] ReportField[] Fields);

/// <summary>数据范围内的组织选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="ParentId">上级节点标识。</param>
/// <param name="Name">名称。</param>
public record ReportOrg(long Id, long ParentId, string Name);

/// <summary>报表可选数据集和组织。</summary>
/// <param name="Datasets">可用数据集。</param>
/// <param name="Orgs">可选组织。</param>
/// <param name="Sources">可供定义数据集的报表来源及字段。</param>
public record ReportOptions(List<DatasetOption> Datasets, List<ReportOrg> Orgs, ReportSourceOption[] Sources);

/// <summary>当前有效的查询、导出与分组预算。</summary>
public record ReportLimits(int DefaultPageSize, int MaxPageSize, int MaxSourceRows, int MaxExportRows,
    int MaxDimensions, int QueryTimeoutMs);

/// <summary>动态字段描述，字段名保持稳定，标签按请求语言返回。</summary>
public record ReportField(string Key, string Label, bool Numeric);

/// <summary>按维度和列投影的报表，汇总基于分页前的全量授权结果。</summary>
public record StaffReport(string ScopeLabel, DateTime AsOfTime, Dictionary<string, object> Summary,
    List<Dictionary<string, object>> Rows, int Total, int Page, int PageSize, ReportField[] Columns);
