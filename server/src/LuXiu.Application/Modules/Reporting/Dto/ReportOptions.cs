using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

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
