namespace LuXiu.Core;

/// <summary>在解码前限制图片尺寸。对外只传递二进制数据和 MIME，不暴露图像库的原生对象。</summary>
public interface IImageProcessingService
{
    /// <summary>按上传大小、真实格式和完整像素校验头像或品牌图片，不改变原始内容。</summary>
    Task ValidateUploadAsync(IFormFile file, int maxBytes, CancellationToken cancellationToken);

    /// <summary>验证 PNG、JPEG、WebP 并返回原图像素宽高与实际媒体类型。非法输入抛出 InvalidDataException。</summary>
    ImageMetadata Inspect(ReadOnlySpan<byte> image);

    /// <summary>在给定尺寸内等比缩小，不放大小图，按指定格式和质量导出。</summary>
    byte[] Thumbnail(ReadOnlySpan<byte> image, int maxWidth, int maxHeight, string contentType, int quality);

    /// <summary>保持原始像素尺寸并重新编码。质量范围 1 至 100，PNG 使用无损编码。</summary>
    byte[] Reencode(ReadOnlySpan<byte> image, string contentType, int quality);
}
