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

/// <summary>租户参数的默认值和实际生效值。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="GroupCode">参数分组编码。</param>
/// <param name="ValueType">参数值类型。</param>
/// <param name="DefaultValue">全局默认值。</param>
/// <param name="EffectiveValue">当前生效值，敏感内容已隐藏。</param>
/// <param name="IsOverridden">租户是否覆盖了默认值。</param>
/// <param name="IsSecret">是否属于敏感参数。</param>
/// <param name="HasSecretValue">是否已设置敏感值。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="Description">说明。</param>
public record EffectiveParameter(string Code, string Name, string GroupCode, string ValueType, string DefaultValue,
    string EffectiveValue, bool IsOverridden, bool IsSecret, bool HasSecretValue, int Version, string Description)
{
    /// <summary>配置文件中的非敏感内置初值。</summary>
    public string? BuiltInValue { get; init; }
    /// <summary>生效层级。</summary>
    public bool CanReset => IsOverridden;
    /// <summary>值的来源。</summary>
    public string Source => IsOverridden ? "TENANT" : BuiltInValue != null && BuiltInValue == DefaultValue ? "BUILT_IN" : "SYSTEM";
    /// <summary>枚举选项。</summary>
    public string[]? AllowedValues { get; init; }
    /// <summary>按当前请求语言显示的选项名称，以 allowedValues 的原值为键。非选择型参数为空。</summary>
    public Dictionary<string, string>? OptionLabels { get; init; }
    /// <summary>下界。</summary>
    public int? MinValue { get; init; }
    /// <summary>上界。</summary>
    public int? MaxValue { get; init; }
}
