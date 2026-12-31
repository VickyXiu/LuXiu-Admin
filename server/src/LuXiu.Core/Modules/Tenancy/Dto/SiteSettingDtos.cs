namespace LuXiu.Core;

/// <summary>当前站点品牌原始值和并发版本。</summary>
public record SiteBranding(string? Title, string? ViceTitle, string? Logo, string? Watermark, string? Icp, string? Copyright,
    [property: System.Text.Json.Serialization.JsonRequired] int Version)
{
    /// <summary>本站上传的登录背景图路径，传空移除。</summary>
    public string? LoginBackground { get; init; }
}

/// <summary>公开的登录背景图地址。</summary>
public record SiteBackground(string LoginBackground, long FileId);

/// <summary>公开的站点标志地址。</summary>
public record SiteLogo(string Logo, long FileId);
