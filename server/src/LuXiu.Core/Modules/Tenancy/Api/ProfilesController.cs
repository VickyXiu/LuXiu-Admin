/// <summary>个人资料和头像。</summary>
[Route("api/v1/account")]
public sealed class ProfilesController(ProfileService profiles) : Api
{
    /// <summary>查看个人资料和本人完整手机号。</summary>
    [HttpGet("profile"), ResponseCache(NoStore = true)]
    public Result<MeInfo> Profile() => Send(profiles.Profile());

    /// <summary>更新个人资料。</summary>
    [HttpPut("profile")]
    public Result<MeInfo> Update(ProfileInput input) => Send(profiles.Update(input));

    /// <summary>上传不超过两兆字节的头像。</summary>
    [HttpPost("avatar"), Consumes("multipart/form-data"), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<Result<AvatarResult>> Upload([FromForm] AvatarInput input, CancellationToken cancellation)
        => Send(await profiles.Upload(input.File, cancellation));

    /// <summary>读取所属租户的头像。</summary>
    [HttpGet("avatar/{fileId:long}"), Produces("image/png", "image/jpeg", "image/webp")]
    [ProducesResponseType<FileStreamResult>(200)]
    public async Task<FileStreamResult> Avatar(long fileId, CancellationToken token)
    {
        var (stream, mime) = await profiles.Avatar(fileId, token);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=300";
        return File(stream, mime);
    }
    /// <summary>清除本人头像。</summary>
    [HttpDelete("avatar")]
    public Result<bool> Clear() { profiles.Clear(); return Done(); }
}
