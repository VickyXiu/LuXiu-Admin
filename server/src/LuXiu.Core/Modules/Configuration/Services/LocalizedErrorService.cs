using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>支持数据库译文的错误消息解析。</summary>
public sealed class LocalizedErrorService(TranslationService translations, ILogger<LocalizedErrorService> logger) : IErrorMessageLocalizer
{
    private static readonly BuiltInErrorMessageLocalizer Fallback = new();
    /// <summary>消息实际使用的语种。</summary>
    public string? RenderedLanguage { get; private set; }

    /// <summary>优先使用动态译文，缺失时回退到内置消息。</summary>
    public string Localize(string code, string language, IReadOnlyDictionary<string, object> details)
    {
        try
        {
            if (translations.Error(code, language) is { } content &&
                BuiltInErrorMessageLocalizer.CanRender(content, details))
            {
                RenderedLanguage = language;
                return BuiltInErrorMessageLocalizer.Render(content, details);
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Translation lookup failed for {Code}: {Type}", code, e.GetType().Name);
        }
        RenderedLanguage = RequestLanguage.IsEnglish(language) ? "en-US" : "zh-CN";
        return Fallback.Localize(code, RenderedLanguage, details);
    }
}
