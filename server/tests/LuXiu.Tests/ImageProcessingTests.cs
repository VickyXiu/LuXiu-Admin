using LuXiu.Core;
using SkiaSharp;
using Xunit;

public class ImageProcessingTests
{
    private readonly IImageProcessingService images = new ImageProcessingService();

    private static byte[] Source(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Olive);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    [Theory]
    [InlineData("image/jpeg", 120, 60, 40, 90, 40, 20)]
    [InlineData("image/png", 60, 120, 90, 40, 20, 40)]
    [InlineData("image/webp", 20, 10, 100, 100, 20, 10)]
    [InlineData("image/webp", 1, 100, 1, 2, 1, 2)]
    public void DecodesReencodesAndNeverEnlargesImages(string mime, int width, int height, int maxWidth, int maxHeight,
        int expectedWidth, int expectedHeight)
    {
        var source = Source(width, height);
        Assert.Equal(new ImageMetadata(width, height, "image/png"), images.Inspect(source));
        var converted = images.Reencode(source, mime, 88);
        Assert.Equal(new ImageMetadata(width, height, mime), images.Inspect(converted));
        var result = images.Thumbnail(converted, maxWidth, maxHeight, mime, 90);
        Assert.Equal(new ImageMetadata(expectedWidth, expectedHeight, mime), images.Inspect(result));
    }

    [Fact]
    public void RejectsInvalidPixelsDimensionsAndEncodingRequests()
    {
        var source = Source(32, 16);
        Assert.Throws<InvalidDataException>(() => images.Inspect([]));
        Assert.Throws<InvalidDataException>(() => images.Inspect(source.AsSpan(0, 40)));
        Assert.Throws<InvalidDataException>(() => images.Inspect(Source(8193, 1)));
        Assert.Throws<InvalidDataException>(() => images.Inspect(Source(1, 8193)));
        Assert.Throws<ArgumentOutOfRangeException>(() => images.Thumbnail(source, 0, 8, "image/png", 90));
        Assert.Throws<ArgumentOutOfRangeException>(() => images.Reencode(source, "image/jpeg", 101));
        Assert.Throws<ArgumentException>(() => images.Reencode(source, "image/svg+xml", 90));
    }
}
