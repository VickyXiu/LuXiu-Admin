using System.Globalization;
using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>内置中英文错误消息解析。</summary>
public sealed partial class BuiltInErrorMessageLocalizer : IErrorMessageLocalizer
{
    [GeneratedRegex(@"{([A-Za-z][A-Za-z0-9]*)}")]
    private static partial Regex Parameter();

    /// <summary>按错误码和语种解析消息。</summary>
    public string Localize(string code, string language, IReadOnlyDictionary<string, object> details)
    {
        var entry = ErrorCatalog.All.GetValueOrDefault(code) ?? ErrorCatalog.All[ErrorCodes.InternalError];
        var template = RequestLanguage.IsEnglish(language) ? entry.English : entry.Chinese;
        return Render(template, details);
    }

    /// <summary>避免配置错误的动态模板向客户端返回未替换的占位符。</summary>
    internal static bool CanRender(string template, IReadOnlyDictionary<string, object> details) =>
        !string.IsNullOrWhiteSpace(template) && Parameter().Matches(template).All(m => details.ContainsKey(m.Groups[1].Value));

    /// <summary>使用详情参数替换消息占位符。</summary>
    public static string Render(string template, IReadOnlyDictionary<string, object> details)
    {
        return Parameter().Replace(template, match =>
            details.TryGetValue(match.Groups[1].Value, out var value)
                ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? "" : match.Value);
    }
}
