using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>启用语种及日期时间格式。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Direction">文字排版方向。</param>
/// <param name="DateFormat">日期格式。</param>
/// <param name="TimeFormat">时间格式。</param>
/// <param name="WeekStart">每周首日。</param>
public record ActiveLanguage(string Code, string Name, string Direction, string DateFormat, string TimeFormat, int WeekStart)
{
    /// <summary>是否为当前范围默认语种。</summary>
    public bool IsDefault { get; init; }
    /// <summary>发布版本。</summary>
    public int PublishedVersion { get; init; }
}

/// <summary>界面文案及对应版本。</summary>
public record LanguageBundle(string Code, Dictionary<string, string> Texts, int Version, int PublishedVersion)
{
    /// <summary>当前版本含企业自定义内容。</summary>
    public bool IsOverridden { get; init; }
    /// <summary>可移除草稿或发布覆盖。</summary>
    public bool CanReset { get; init; }
    /// <summary>草稿或已发布版本中可单独恢复的企业覆盖键，包含已删除的词条。</summary>
    [Required]
    public string[] OverriddenKeys { get; init; } = [];
}

/// <summary>当前数据域可翻译的菜单节点。</summary>
/// <param name="Id">菜单标识。</param>
/// <param name="ParentId">上级菜单标识，根节点为零。</param>
/// <param name="Title">当前请求语言的菜单标题。</param>
/// <param name="SortNo">同级排序号。</param>
public sealed record TranslationMenuOption([property: Required] long Id, [property: Required] long ParentId,
    [property: Required] string Title, [property: Required] int SortNo);

/// <summary>错误提示翻译目标。</summary>
/// <param name="Value">用作翻译字段名的语义错误码。</param>
/// <param name="Label">当前请求语言的内置消息模板，保留翻译占位符。</param>
public sealed record TranslationErrorOption(string Value, string Label);

/// <summary>按键合并草稿，空白值删除。</summary>
public record DraftChange(Dictionary<string, string?> Texts, int Version);

/// <summary>发布指定的草稿版本。</summary>
public record PublishChange(int Version);

/// <summary>企业可用语种，空集合恢复继承。</summary>
public record LanguageSet(string[] Codes);

/// <summary>个人语种，可清空。</summary>
public record PreferredLanguage(string? Code);

/// <summary>语种与地区格式设置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="IsoCode">语言标准代码。</param>
/// <param name="UrlCode">语种地址编码。</param>
/// <param name="Direction">文字排版方向。</param>
/// <param name="DateFormat">日期格式。</param>
/// <param name="TimeFormat">时间格式。</param>
/// <param name="WeekStart">每周首日。</param>
/// <param name="Grouping">数字分组规则。</param>
/// <param name="DecimalPoint">小数分隔符。</param>
/// <param name="ThousandsSep">千位分隔符。</param>
/// <param name="Active">是否启用。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="IsDefault">设为默认，自动取消原默认语种。</param>
public record LanguageInput(string Code, string Name, string? IsoCode = null, string? UrlCode = null,
    [Required] string? Direction = null, string? DateFormat = null, string? TimeFormat = null, [Required] int? WeekStart = null,
    string? Grouping = null, string? DecimalPoint = null, string? ThousandsSep = null, [Required] bool? Active = null, int? Version = null, [Required] bool? IsDefault = null);

/// <summary>单个业务字段的译文。</summary>
/// <param name="EntityName">实体名称。</param>
/// <param name="EntityId">翻译对象标识，错误码使用0。</param>
/// <param name="FieldName">翻译字段名，错误消息使用语义错误码。</param>
/// <param name="LangCode">目标语种编码。</param>
/// <param name="Content">字段译文。</param>
/// <param name="Version">乐观锁版本号。</param>
public record TranslationInput(string EntityName, long EntityId, string FieldName, string LangCode, string Content, int? Version = null);

/// <summary>单一语种的字段内容。</summary>
/// <param name="LangCode">目标语种编码。</param>
/// <param name="Content">字段译文，空白表示删除。</param>
public record TranslationValue(string LangCode, string? Content);

/// <summary>同一业务字段的多语种翻译，空白内容表示删除。</summary>
/// <param name="EntityName">实体名称。</param>
/// <param name="EntityId">翻译对象标识，错误码使用0。</param>
/// <param name="FieldName">翻译字段名，错误消息使用语义错误码。</param>
/// <param name="Translations">按语种提交的译文。</param>
public record TranslationBatch(string EntityName, long EntityId, string FieldName, TranslationValue[] Translations);
