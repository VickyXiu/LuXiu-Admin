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
public record LanguageBundle(string Code, Dictionary<string, string> Texts, int Version, int PublishedVersion);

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
