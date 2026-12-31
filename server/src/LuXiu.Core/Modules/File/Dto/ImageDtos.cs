namespace LuXiu.Core;

/// <summary>完成解码校验后的图片尺寸和媒体类型。</summary>
public sealed record ImageMetadata(int Width, int Height, string ContentType);
