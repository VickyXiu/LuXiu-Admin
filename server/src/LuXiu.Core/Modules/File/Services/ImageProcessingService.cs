using SkiaSharp;

namespace LuXiu.Core;

/// <summary>跨平台静态图片处理，限制压缩输入与解码内存，所有原生资源随单次处理释放。</summary>
public sealed class ImageProcessingService : IImageProcessingService
{
    private const int MaxBytes = 16 * 1024 * 1024;
    private const int MaxSide = 8192;
    private const long MaxPixels = 16L * 1024 * 1024;

    /// <inheritdoc/>
    public async Task ValidateUploadAsync(IFormFile file, int maxBytes, CancellationToken cancellationToken)
    {
        FileService.Check(file, Math.Min(maxBytes, MaxBytes));
        using var stream = file.OpenReadStream();
        var bytes = new byte[checked((int)file.Length)];
        try
        {
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (Inspect(bytes).ContentType != file.ContentType) throw new Fault(ErrorCodes.AvatarInvalid);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new Fault(ErrorCodes.AvatarInvalid);
        }
    }

    /// <inheritdoc/>
    public ImageMetadata Inspect(ReadOnlySpan<byte> image)
    {
        using var bitmap = Decode(image, out var mime);
        return new(bitmap.Width, bitmap.Height, mime);
    }

    /// <inheritdoc/>
    public byte[] Thumbnail(ReadOnlySpan<byte> image, int maxWidth, int maxHeight, string contentType, int quality)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxHeight);
        using var source = Decode(image, out _);
        var scale = Math.Min((double)maxWidth / source.Width, (double)maxHeight / source.Height);
        if (scale >= 1) return Encode(source, contentType, quality);
        var size = new SKSizeI(Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(source.Height * scale)));
        using var resized = source.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidDataException("Image resize failed.");
        return Encode(resized, contentType, quality);
    }

    /// <inheritdoc/>
    public byte[] Reencode(ReadOnlySpan<byte> image, string contentType, int quality)
    {
        using var bitmap = Decode(image, out _);
        return Encode(bitmap, contentType, quality);
    }

    private static SKBitmap Decode(ReadOnlySpan<byte> bytes, out string mime)
    {
        if (bytes.Length is 0 or > MaxBytes) throw new InvalidDataException("Invalid image size.");
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException("Invalid image.");
        mime = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => throw new InvalidDataException("Unsupported image format.")
        };
        var info = codec.Info;
        if (info.Width is <= 0 or > MaxSide || info.Height is <= 0 or > MaxSide || (long)info.Width * info.Height > MaxPixels)
            throw new InvalidDataException("Image dimensions exceed the decode limit.");

        // 显式检查解码结果，不能让仅有文件头或截断的图片作为成功结果返回。
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap();
        try
        {
            if (!bitmap.TryAllocPixels(target) || codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
                throw new InvalidDataException("Image decode failed.");
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static byte[] Encode(SKBitmap bitmap, string contentType, int quality)
    {
        if (quality is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(quality));
        var format = contentType switch
        {
            "image/png" => SKEncodedImageFormat.Png,
            "image/jpeg" => SKEncodedImageFormat.Jpeg,
            "image/webp" => SKEncodedImageFormat.Webp,
            _ => throw new ArgumentException("Unsupported image format.", nameof(contentType))
        };
        using var encoded = bitmap.Encode(format, quality) ?? throw new InvalidDataException("Image encoding failed.");
        return encoded.ToArray();
    }
}
