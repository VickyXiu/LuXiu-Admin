using System.Text;
using Microsoft.Net.Http.Headers;

namespace LuXiu.Core;

/// <summary>按配置验证预览内容并生成受限的内联响应。</summary>
public sealed class FilePreviewService(ParameterService parameters)
{
    /// <summary>只允许已支持且系统启用的媒体类型。</summary>
    public static string[] Allowed(ParameterService parameters) => FilePreview.ParseTypes(parameters.PreviewMediaTypes);

    /// <summary>按实际内容识别媒体，文本仅以纯文本展示。</summary>
    public static string? Detect(Stream content, string name)
    {
        Span<byte> data = stackalloc byte[16];
        var b = data[..content.ReadAtLeast(data, data.Length, throwOnEndOfStream: false)];
        content.Position = 0;
        if (FilePreview.Signature(b) is { } type) return type;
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
    public FileStreamResult Inline(HttpResponse response, (Stream Stream, string Name) file)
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
