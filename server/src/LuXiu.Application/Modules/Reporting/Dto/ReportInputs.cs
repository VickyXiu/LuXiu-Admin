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
/// <param name="Dimensions">兼容原维度字段。</param>
/// <param name="Metrics">内置指标。</param>
public record ReportQuery(Dictionary<string, JsonElement>? Filters = null, int Page = 1, int? PageSize = null, string? Format = null,
    string[]? GroupBy = null, string[]? Columns = null, ReportAggregate[]? Aggregates = null,
    ReportSort? Sort = null, string[]? Dimensions = null, string[]? Metrics = null);
