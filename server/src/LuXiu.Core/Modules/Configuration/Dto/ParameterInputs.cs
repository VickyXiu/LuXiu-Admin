using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>系统参数定义及租户覆盖策略。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="GroupCode">参数分组编码。</param>
/// <param name="ValueType">参数值类型。</param>
/// <param name="DefaultValue">全局默认值。</param>
/// <param name="IsTenantOverridable">是否允许租户覆盖默认值。</param>
/// <param name="IsSecret">是否属于敏感参数。</param>
/// <param name="Description">说明。</param>
/// <param name="Version">乐观锁版本号。</param>
public record ParameterInput(string Code, string Name, string GroupCode, string ValueType, string? DefaultValue = null,
    [Required] bool? IsTenantOverridable = null, [Required] bool? IsSecret = null, string? Description = null, int? Version = null);

/// <summary>按编码更新本租户参数。</summary>
/// <param name="Value">值。</param>
/// <param name="Version">乐观锁版本号。</param>
public record OverrideValue(string? Value = null, int? Version = null);

/// <summary>提醒日期、通知渠道及是否由指定企业计划接管。</summary>
public record ReminderSettings(int[] Days, string Channel, bool ExplicitPlan = false);
