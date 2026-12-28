using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>数据集来源和列配置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="SourceType">数据源类型。</param>
/// <param name="Description">说明。</param>
/// <param name="ColumnsJson">列定义的JSON字符串。</param>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record DatasetInput(string Code, string Name, [Required] string? SourceType = null, string? Description = null,
    [Required] string? ColumnsJson = null, [Required] int? Status = null, int? Version = null);

/// <summary>数据集授权租户范围。</summary>
/// <param name="TenantIds">授权租户标识列表。</param>
public record GrantInput(long[] TenantIds);
