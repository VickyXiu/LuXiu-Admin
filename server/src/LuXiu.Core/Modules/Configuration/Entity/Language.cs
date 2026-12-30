namespace LuXiu.Core;

/// <summary>系统语种与地区格式。</summary>
[SugarTable("sys_lang")]
[SugarIndex("uq_sys_lang_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Language : BaselineEntry, IDefaultOption
{
    long IDefaultOption.DefaultGroup => 0;

    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => BuiltIn;

    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 32)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>语言标准代码。</summary>
    [SugarColumn(ColumnName = "iso_code", Length = 32)]
    public string IsoCode { get; set; } = "";
    /// <summary>语种地址编码。</summary>
    [SugarColumn(ColumnName = "url_code", Length = 32)]
    public string UrlCode { get; set; } = "";
    /// <summary>文字排版方向。</summary>
    [SugarColumn(ColumnName = "direction", Length = 8)]
    public string Direction { get; set; } = "";
    /// <summary>日期格式。</summary>
    [SugarColumn(ColumnName = "date_format", Length = 64)]
    public string DateFormat { get; set; } = "";
    /// <summary>时间格式。</summary>
    [SugarColumn(ColumnName = "time_format", Length = 64)]
    public string TimeFormat { get; set; } = "";
    /// <summary>每周首日。</summary>
    [SugarColumn(ColumnName = "week_start")]
    public int WeekStart { get; set; }
    /// <summary>数字分组规则。</summary>
    [SugarColumn(ColumnName = "grouping", Length = 32)]
    public string Grouping { get; set; } = "";
    /// <summary>小数分隔符。</summary>
    [SugarColumn(ColumnName = "decimal_point", Length = 8)]
    public string DecimalPoint { get; set; } = "";
    /// <summary>千位分隔符。</summary>
    [SugarColumn(ColumnName = "thousands_sep", Length = 8)]
    public string ThousandsSep { get; set; } = "";
    /// <summary>是否启用。</summary>
    [SugarColumn(ColumnName = "active")]
    public bool Active { get; set; }
    /// <summary>是否为内置记录。</summary>
    [SugarColumn(ColumnName = "built_in")]
    public bool BuiltIn { get; set; }
    /// <summary>默认语种。</summary>
    [SugarColumn(ColumnName = "is_default", DefaultValue = "0")]
    public bool IsDefault { get; set; }
    /// <summary>已发布的界面资源版本。</summary>
    [SugarColumn(ColumnName = "published_version", DefaultValue = "0")]
    public int PublishedVersion { get; set; }
}
