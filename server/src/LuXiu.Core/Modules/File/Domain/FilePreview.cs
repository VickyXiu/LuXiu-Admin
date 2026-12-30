namespace LuXiu.Core;

/// <summary>文件资料和公告附件共用的媒体签名规则。</summary>
public static class FilePreview
{
    /// <summary>允许在线展示的媒体类型。</summary>
    public static string[] Types => ["image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "image/avif", "application/pdf", "text/plain"];

    internal static string[] ParseTypes(string value) => value.ToLowerInvariant()
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();

    /// <summary>从文件头识别媒体类型，不信任上传声明。</summary>
    public static string? Signature(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith("%PDF-"u8)) return "application/pdf";
        if (b.StartsWith((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10])) return "image/png";
        if (b.StartsWith((ReadOnlySpan<byte>)[255,216,255])) return "image/jpeg";
        if (b.StartsWith("GIF87a"u8) || b.StartsWith("GIF89a"u8)) return "image/gif";
        if (b.Length >= 12 && b.StartsWith("RIFF"u8) && b[8..].StartsWith("WEBP"u8)) return "image/webp";
        if (b.Length == 16 && b.StartsWith("BM"u8) && b[6..].StartsWith("\0\0\0\0"u8)) return "image/bmp";
        if (b.Length >= 12 && (b[4..].StartsWith("ftypavif"u8) || b[4..].StartsWith("ftypavis"u8))) return "image/avif";
        return null;
    }
}
