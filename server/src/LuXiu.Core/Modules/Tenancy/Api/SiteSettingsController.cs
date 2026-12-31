using Microsoft.AspNetCore.Authorization;

/// <summary>当前租户品牌设置。</summary>
[Route("api/v1/site-settings")]
public sealed class SiteSettingsController(SiteSettingService site) : Api
{
    /// <summary>查看本站品牌原值。</summary>
    [HttpGet]
    public Result<SiteBranding> Read() => Send(site.Read());

    /// <summary>按版本保存本站品牌。</summary>
    [HttpPut]
    public Result<SiteBranding> Update(SiteBranding input) => Send(site.Update(input));

    /// <summary>上传公开登录背景图，支持 5 MiB 以内的 PNG、JPEG 或 WebP。</summary>
    [HttpPost("login-background"), Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<Result<SiteBackground>> UploadBackground([FromForm] AvatarInput input, CancellationToken token) => Send(await site.UploadBackground(input, token));

    /// <summary>上传公开品牌图片，返回可填入品牌设置的地址。</summary>
    [HttpPost("logo"), Consumes("multipart/form-data"), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<Result<SiteLogo>> Upload([FromForm] AvatarInput input, CancellationToken token) => Send(await site.Upload(input, token));

    /// <summary>匿名读取指定租户公开上传的品牌图片。</summary>
    [AllowAnonymous, HttpGet("logo/{id}"), Produces("image/png", "image/jpeg", "image/webp")]
    public Task<FileStreamResult> Logo(string id, CancellationToken token)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return site.Logo(id, token);
    }

    /// <summary>匿名读取指定租户公开上传的登录背景图。</summary>
    [AllowAnonymous, HttpGet("login-background/{id}"), Produces("image/png", "image/jpeg", "image/webp")]
    public Task<FileStreamResult> Background(string id, CancellationToken token)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return site.Background(id, token);
    }
}
