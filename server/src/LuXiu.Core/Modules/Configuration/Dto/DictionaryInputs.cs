using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>字典类型保存参数。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="IsTenant">租户是否可用，取值为Y或N。</param>
/// <param name="OrderNo">排序号。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="SysFlag">是否为系统保护项，取值为Y或N。</param>
public record TypeInput(string Code, string Name, [Required] string? IsTenant = null, [Required] int? OrderNo = null, [Required] int? Status = null,
    string? Remark = null, int? Version = null, [Required] string? SysFlag = null);

/// <summary>字典项内容与归属设置。</summary>
/// <param name="DictTypeId">所属字典类型标识。</param>
/// <param name="Label">显示标签。</param>
/// <param name="Value">值。</param>
/// <param name="OwnerScope">字典项归属，宿主域仅允许 SYSTEM，企业仅允许 TENANT。</param>
/// <param name="Code">业务编码。</param>
/// <param name="TagType">标签类型。</param>
/// <param name="StyleSetting">显示样式设置。</param>
/// <param name="ClassSetting">样式类名。</param>
/// <param name="ExtData">扩展数据的JSON字符串。</param>
/// <param name="IsDefault">是否为默认项。</param>
/// <param name="OrderNo">排序号。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
public record ItemInput(long DictTypeId, string Label, string Value, [Required] string? OwnerScope = null, string? Code = null,
    string? TagType = null, string? StyleSetting = null, string? ClassSetting = null, string? ExtData = null,
    [Required] bool? IsDefault = null, [Required] int? OrderNo = null, [Required] int? Status = null, string? Remark = null, int? Version = null);
