using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>全局参数定义和默认值。</summary>
[SugarTable("sys_parameter")]
[SugarIndex("uq_sys_parameter_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Parameter : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => BuiltIn;

    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>参数分组编码。</summary>
    [SugarColumn(ColumnName = "group_code", Length = 64)]
    public string GroupCode { get; set; } = "";
    /// <summary>参数值类型。</summary>
    [SugarColumn(ColumnName = "value_type", Length = 16)]
    public string ValueType { get; set; } = "";
    /// <summary>全局默认值。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "default_value", ColumnDataType = "longtext")]
    public string DefaultValue { get; set; } = "";
    /// <summary>是否允许租户覆盖默认值。</summary>
    [SugarColumn(ColumnName = "is_tenant_overridable")]
    public bool IsTenantOverridable { get; set; }
    /// <summary>是否属于敏感参数。</summary>
    [SugarColumn(ColumnName = "is_secret")]
    public bool IsSecret { get; set; }
    /// <summary>说明。</summary>
    [SugarColumn(ColumnName = "description", Length = 500)]
    public string Description { get; set; } = "";
    /// <summary>是否为内置记录。</summary>
    [SugarColumn(ColumnName = "built_in")]
    public bool BuiltIn { get; set; }
    /// <summary>供界面显示的参数值，敏感内容已隐藏。</summary>
    [SugarColumn(IsIgnore = true), JsonPropertyName("defaultValue")]
    public string DisplayValue => IsSecret ? Mask(DefaultValue) : DefaultValue;
    /// <summary>是否已设置敏感值。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasSecretValue => IsSecret && DefaultValue.Length > 0;
    /// <summary>隐藏敏感参数值。</summary>
    public static string Mask(string value) => value.Length == 0 ? "" : "******";
    /// <summary>配置内置初值</summary>
    [SugarColumn(IsIgnore = true)]
    public string? BuiltInValue { get; set; }
    /// <summary>下界</summary>
    [SugarColumn(IsIgnore = true)]
    public int? MinValue { get; set; }
    /// <summary>上界</summary>
    [SugarColumn(IsIgnore = true)]
    public int? MaxValue { get; set; }
    /// <summary>枚举选项</summary>
    [SugarColumn(IsIgnore = true)]
    public string[]? AllowedValues { get; set; }
    /// <summary>按当前请求语言显示的选项名称，以 allowedValues 的原值为键。非选择型参数为空。</summary>
    [SugarColumn(IsIgnore = true)]
    public Dictionary<string, string>? OptionLabels { get; internal set; }
    /// <summary>当前值来源，内置初值或全局维护。</summary>
    [SugarColumn(IsIgnore = true)]
    public string Source => IsOverridden ? "TENANT" : BuiltInValue != null && DefaultValue == BuiltInValue ? "BUILT_IN" : TenantId == Store.System ? "SYSTEM" : "TENANT";
}
