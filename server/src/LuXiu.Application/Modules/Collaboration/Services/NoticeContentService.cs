using AngleSharp.Dom;
using Ganss.Xss;
using System.Text.RegularExpressions;

namespace LuXiu.Application;

internal static class NoticeContentService
{
    private static readonly Regex Alignment = new(
        @"\A\s*text-align\s*:\s*(left|center|right)\s*;?\s*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly HashSet<string> Allowed = ["p", "br", "strong", "b", "em", "i", "u", "s", "h1", "h2",
        "h3", "h4", "ul", "ol", "li", "blockquote", "pre", "code", "table", "thead", "tbody", "tr", "th", "td", "hr", "a", "span"];

    /// <summary>按正文格式校验并清洗内容。</summary>
    public static string Format(string format) => format switch
    {
        "PLAIN" or "HTML" => format,
        _ => throw new Fault(ErrorCodes.NoticeOptionInvalid, ("field", "contentFormat"))
    };
    private static string Checked(string content)
    {
        var body = Required(content, 2_000_000, "content");
        if (body.Length > 1_000_000 && body.EnumerateRunes().Count() > 1_000_000)
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "content"));
        return body;
    }
    public static string Validate(string format, string content) =>
        format == "HTML" ? Clean(Checked(content)) : Checked(content);

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer { KeepChildNodes = true };
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedTags.UnionWith(Allowed);
        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.Add("href");
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.UnionWith(["http", "https", "mailto"]);
        sanitizer.AllowedCssProperties.Clear();
        sanitizer.PostProcessNode += (_, args) =>
        {
            if (args.Node is not IElement element || !element.HasAttribute("href")) return;
            if (element.LocalName != "a" || !Uri.TryCreate(element.GetAttribute("href"), UriKind.Absolute, out var uri)
                || !sanitizer.AllowedSchemes.Contains(uri.Scheme))
            {
                element.RemoveAttribute("href");
                return;
            }
            element.SetAttribute("href", uri.AbsoluteUri);
            element.SetAttribute("rel", "noopener noreferrer");
            element.SetAttribute("target", "_blank");
        };
        return sanitizer;
    }

    private static string Clean(string content)
    {
        using var document = Sanitizer.HtmlParserFactory().ParseDocument(content);
        var body = document.Body ?? throw new Fault(ErrorCodes.FieldRequired, ("field", "content"));
        foreach (var element in body.QuerySelectorAll("script,style,iframe,svg,math,object,form")) element.Remove();

        // 检查原始整条声明，禁止从混合样式中挑出单个合法属性。
        var alignments = new List<(IElement Element, string Alignment)>();
        foreach (var element in body.QuerySelectorAll("*"))
        {
            if (element.Ancestors().Skip(66).Any()) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "content"));
            if (element.LocalName is "p" or "h1" or "h2" or "h3" or "h4" &&
                element.GetAttribute("style") is { } style && Alignment.Match(style) is { Success: true } match)
                alignments.Add((element, match.Groups[1].Value.ToLowerInvariant()));
        }
        Sanitizer.SanitizeDom(document, body);
        foreach (var (element, alignment) in alignments)
            element.SetAttribute("style", "text-align: " + alignment);
        if (string.IsNullOrWhiteSpace(body.TextContent)) throw new Fault(ErrorCodes.FieldRequired, ("field", "content"));
        return Checked(body.InnerHtml);
    }
}
