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
