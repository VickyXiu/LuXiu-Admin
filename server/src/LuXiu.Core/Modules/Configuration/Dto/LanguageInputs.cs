using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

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
