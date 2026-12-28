using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace LuXiu.Core;

/// <summary>文件资料与公告附件共用的签名识别及受控响应。</summary>
public static class FilePreview
{
    /// <summary>允许在线展示的媒体类型。</summary>
    public static string[] Types => ["image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "image/avif", "application/pdf", "text/plain"];

    internal static string[] ParseTypes(string value) => value.ToLowerInvariant()
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();

    /// <summary>只允许已支持且平台启用的媒体类型。</summary>
    public static string[] Allowed(Parameters parameters) => ParseTypes(parameters.PreviewMediaTypes);

    /// <summary>按实际内容识别媒体，文本仅以纯文本展示。</summary>
    public static string? Detect(Stream content, string name)
    {
        Span<byte> data = stackalloc byte[16];
        var b = data[..content.ReadAtLeast(data, data.Length, throwOnEndOfStream: false)];
        content.Position = 0;
        if (b.StartsWith("%PDF-"u8)) return "application/pdf";
        if (b.StartsWith((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10])) return "image/png";
        if (b.StartsWith((ReadOnlySpan<byte>)[255,216,255])) return "image/jpeg";
        if (b.StartsWith("GIF87a"u8) || b.StartsWith("GIF89a"u8)) return "image/gif";
        if (b.Length >= 12 && b.StartsWith("RIFF"u8) && b[8..].StartsWith("WEBP"u8)) return "image/webp";
        if (b.Length == 16 && b.StartsWith("BM"u8) && b[6..].StartsWith("\0\0\0\0"u8)) return "image/bmp";
        if (b.Length >= 12 && (b[4..].StartsWith("ftypavif"u8) || b[4..].StartsWith("ftypavis"u8))) return "image/avif";
        if (Path.GetExtension(name).ToLowerInvariant() is not (".txt" or ".md" or ".csv" or ".log")) return null;
        try
        {
            using var text = new StreamReader(content, new UTF8Encoding(false, true), false, 8192, leaveOpen: true);
            var buffer = new char[8192];
            while (text.Read(buffer, 0, buffer.Length) is var read && read > 0)
                if (buffer.AsSpan(0, read).Contains('\0')) return null;
            return "text/plain";
        }
        catch (DecoderFallbackException) { return null; }
        finally { content.Position = 0; }
    }

    /// <summary>忽略上传声明的 MIME，重新检查内容，禁用嗅探、脚本和缓存。</summary>
    public static FileStreamResult Inline(HttpResponse response, (FileStream Stream, string Name) file, Parameters parameters)
    {
        try
        {
            var type = Detect(file.Stream, file.Name) ?? throw new Fault(ErrorCodes.FilePreviewUnsupported);
            if (!Allowed(parameters).Contains(type)) throw new Fault(ErrorCodes.FilePreviewUnsupported);
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(file.Name);
            response.Headers.ContentDisposition = disposition.ToString();
            response.Headers.XContentTypeOptions = "nosniff";
            response.Headers.CacheControl = "private, no-store";
            response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'; base-uri 'none'; form-action 'none'";
            return new FileStreamResult(file.Stream, type == "text/plain" ? "text/plain; charset=utf-8" : type);
        }
        catch { file.Stream.Dispose(); throw; }
    }
}
