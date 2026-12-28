using System.Net;
using System.Text.RegularExpressions;

namespace LuXiu.Application;

/// <summary>校验 hiprint getJson() 布局。仅接受静态选项，不执行模板代码。</summary>
internal static class PrintDocument
{
    private static Fault Invalid() => new(ErrorCodes.PrintBindingInvalid);
    private static readonly Regex UnsafeOption = new(
        @"^on[a-z]|formatter|styler|callback|script|handler|function|renderer|^html$|^href$|^url$|^events?$|^tid$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex UnsafeText = new(
        @"[<>\\]|(?:javascript|vbscript|data|file|blob):|(?:https?:)?//|url\(|expression\(|@import|=>|function\(",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    internal static bool SafeKey(string key) => key.Length is > 0 and <= 128 &&
        key is not ("__proto__" or "prototype" or "constructor" or "toString" or "valueOf" or "hasOwnProperty") &&
        key.All(c => char.IsLetterOrDigit(c) || c is '_' or '-');

    private static JsonElement Member(JsonElement node, string name, JsonValueKind kind)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(name, out var value) || value.ValueKind != kind)
            throw Invalid();
        return value;
    }

    private static void Measure(JsonElement node, string key, double max, bool position = false)
    {
        var value = Member(node, key, JsonValueKind.Number);
        if (!value.TryGetDouble(out var number) || !double.IsFinite(number) || number > max ||
            number < 0 || (!position && number == 0)) throw Invalid();
    }

    private static void InlineImage(string source)
    {
        var comma = source.IndexOf(',');
        if (comma < 0 || source[..comma] is not ("data:image/png;base64" or "data:image/jpeg;base64" or "data:image/webp;base64"))
            throw Invalid();
        var bytes = new byte[source.Length];
        if (!Convert.TryFromBase64String(source[(comma + 1)..], bytes, out var count)) throw Invalid();
        using var stream = new MemoryStream(bytes, 0, count, false);
        if (FilePreview.Detect(stream, "") != source[5..(comma - 7)]) throw Invalid();
    }

    private static void Inspect(JsonElement node, int maxText, int depth, string key = "")
    {
        if (depth > 16) throw Invalid();
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in node.EnumerateObject())
                {
                    var name = property.Name;
                    if (!SafeKey(name) || !names.Add(name) || UnsafeOption.IsMatch(name) ||
                        name == "elements" || name == "panels" && depth != 0 ||
                        name == "printElements" && depth != 2) throw Invalid();
                    if (name is "field" or "src" && property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                        throw Invalid();
                    Inspect(property.Value, maxText, depth + 1, name);
                }
                break;
            case JsonValueKind.Array:
                foreach (var child in node.EnumerateArray()) Inspect(child, maxText, depth + 1, key);
                break;
            case JsonValueKind.String:
                var text = node.GetString()!;
                if (text.Length == 0) return;
                if (key == "src") { InlineImage(text); return; }
                if (key == "field" && !text.Split('.').All(SafeKey)) throw Invalid();
                if (text.Length > maxText && key != "type") throw Invalid();
                var normalized = string.Concat(WebUtility.HtmlDecode(text).Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)));
                if (UnsafeText.IsMatch(normalized)) throw Invalid();
                break;
            case JsonValueKind.Number:
                if (!node.TryGetDouble(out var number) || !double.IsFinite(number)) throw Invalid();
                break;
        }
    }

    internal static HashSet<long> Validate(string layout, PrintLimits limits)
    {
        using var doc = JsonDocument.Parse(Documents.Validate(layout, "layoutJson"));
        var panels = Member(doc.RootElement, "panels", JsonValueKind.Array);
        if (layout.Length > 1_000_000 || panels.GetArrayLength() is 0 or > 100) throw Invalid();
        Inspect(doc.RootElement, limits.MaxTextLength, 0);
        var remaining = limits.MaxElements;
        HashSet<long> images = [];
        foreach (var panel in panels.EnumerateArray())
        {
            Measure(panel, "width", limits.MaxWidth);
            Measure(panel, "height", limits.MaxHeight);
            var elements = Member(panel, "printElements", JsonValueKind.Array);
            remaining -= elements.GetArrayLength();
            if (remaining < 0) throw Invalid();
            foreach (var element in elements.EnumerateArray())
            {
                var descriptor = Member(element, "printElementType", JsonValueKind.Object);
                var type = Member(descriptor, "type", JsonValueKind.String).GetString();
                if (type is not ("text" or "longText" or "table" or "image" or "hline" or "vline" or
                    "rect" or "oval" or "barcode" or "qrcode")) throw Invalid();
                var options = Member(element, "options", JsonValueKind.Object);
                // 面板使用毫米，元素坐标与尺寸使用磅。
                foreach (var key in new[] { "left", "top", "width", "height" })
                    if (options.TryGetProperty(key, out _))
                        Measure(options, key, (key is "left" or "width" ? limits.MaxWidth : limits.MaxHeight) * 72d / 25.4,
                            key is "left" or "top" || type is "hline" or "vline");
                if (type != "image") continue;
                if (descriptor.TryGetProperty("field", out _) || descriptor.TryGetProperty("data", out _)) throw Invalid();
                if (options.TryGetProperty("field", out var field) && !string.IsNullOrEmpty(field.GetString()))
                {
                    var path = field.GetString()!;
                    if (!path.StartsWith("images.f", StringComparison.Ordinal) ||
                        !long.TryParse(path.AsSpan(8), out var id) || id <= 0 || path != $"images.f{id}") throw Invalid();
                    images.Add(id);
                }
            }
        }
        return images;
    }
}
