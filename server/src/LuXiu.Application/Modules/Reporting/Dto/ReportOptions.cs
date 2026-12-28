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
public record DatasetOption(long Id, string Code, string Name, string Description, string SourceType, ReportField[] Fields, string[] Metrics);

/// <summary>数据范围内的组织选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="ParentId">上级节点标识。</param>
/// <param name="Name">名称。</param>
public record ReportOrg(long Id, long ParentId, string Name);

/// <summary>报表可选数据集和组织。</summary>
/// <param name="Datasets">可用数据集。</param>
/// <param name="Orgs">可选组织。</param>
public record ReportOptions(List<DatasetOption> Datasets, List<ReportOrg> Orgs);
