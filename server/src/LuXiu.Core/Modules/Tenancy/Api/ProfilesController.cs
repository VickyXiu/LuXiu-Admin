/// <summary>个人资料和头像。</summary>
[Route("api/v1/account")]
public sealed class ProfilesController(ProfileService profiles) : Api
{
    /// <summary>获取本人动态口令启用状态。</summary>
    [HttpGet("totp")]
    public Result<TotpStatus> Totp() => Send(profiles.TotpStatus());

    /// <summary>为当前会话生成临时动态口令密钥，五分钟内验证后生效。</summary>
    [HttpPost("totp/setup")]
    public async Task<Result<TotpSetup>> SetupTotp(CancellationToken ct) => Send(await profiles.SetupTotp(ct));

    /// <summary>校验本人密码和六位动态口令，启用双因素认证。</summary>
    [HttpPost("totp/enable")]
    public async Task<Result<TotpStatus>> EnableTotp(TotpChange input, CancellationToken ct) =>
        Send(await profiles.ChangeTotp(input, true, ct));

    /// <summary>校验本人密码和六位动态口令，关闭双因素认证并清除密钥。</summary>
    [HttpPost("totp/disable")]
    public async Task<Result<TotpStatus>> DisableTotp(TotpChange input, CancellationToken ct) =>
        Send(await profiles.ChangeTotp(input, false, ct));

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
