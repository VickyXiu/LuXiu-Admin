using Microsoft.AspNetCore.Authorization;

/// <summary>身份认证与个人账户接口。</summary>
[Route("api/v1")]
public sealed class AuthController(LoginEntry entry, AuthService auth) : Api
{
    /// <summary>按访问域名和登录设置列出可选企业。</summary>
    [AllowAnonymous, HttpGet("auth/tenants")]
    public Result<TenantChoice[]> Tenants() => Send(entry.Tenants(Request.Host.Host));

    /// <summary>根据域名及企业编码解析品牌。</summary>
    [AllowAnonymous, HttpGet("auth/tenant-branding")]
    public Result<Branding> Brand(string? host, string? tenantCode) => Send(entry.Brand(Request.Host.Host, host, tenantCode));

    /// <summary>获取一次性图形验证码。</summary>
    [AllowAnonymous, HttpGet("auth/captcha")]
    public Result<CaptchaImage> Captcha(string? tenantCode) => Send(entry.Captcha(Request.Host.Host, tenantCode, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "local"));

    /// <summary>一次性校验滑块轨迹，换取登录凭证。</summary>
    [AllowAnonymous, HttpPost("auth/captcha/verify"), RequestSizeLimit(96 * 1024)]
    public Result<CaptchaPass> Verify(CaptchaVerification input, [FromQuery] string? tenantCode) => Send(entry.Verify(Request.Host.Host, input, tenantCode));

    /// <summary>轮换刷新令牌并签发新访问令牌。</summary>
    [AllowAnonymous, HttpPost("auth/refresh")]
    public Result<TokenPair> Refresh(RefreshRequest? input) => Send(auth.Refresh(input?.RefreshToken));

    /// <summary>验证账号并签发登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/login")]
    public async Task<Result<LoginResult>> Login(LoginRequest input) => Send(await entry.Login(Request.Host.Host, input, HttpContext.RequestAborted));

    /// <summary>获取当前用户、租户及有效权限。</summary>
    [HttpGet("auth/me")]
    public Result<MeInfo> Me() => Send(auth.Me());

    /// <summary>退出登录并撤销当前会话。</summary>
    [HttpPost("auth/logout")]
    public Result<bool> Logout(LogoutRequest? input = null)
    {
        auth.Logout(input?.Mode);
        return Done();
    }

    /// <summary>查询当前用户可切换的租户。</summary>
    [HttpGet("tenants/switchable")]
    public Result<TenantChoice[]> Switchable() => Send(entry.Switchable());

    /// <summary>切换租户并换发令牌。</summary>
    [HttpPost("auth/change-tenant")]
    public Result<LoginResult> ChangeTenant(SwitchRequest input) => Send(auth.SwitchTenant(input));

    /// <summary>复核工位锁屏密码，保留当前会话与令牌。</summary>
    [HttpPost("account/verify-password")]
    public Result<bool> VerifyPassword(VerifyPasswordRequest input)
    {
        auth.VerifyPassword(input.Password);
        return Done();
    }

    /// <summary>修改本人密码并换发令牌。</summary>
    [HttpPut("account/password")]
    public Result<LoginResult> ChangePassword(PasswordRequest input) => Send(auth.ChangePassword(input));
    /// <summary>发送企业账户重设链接。</summary>
    [AllowAnonymous, HttpPost("auth/forgot")]
    public async Task<Result<bool>> Forgot(ForgotRequest input, CancellationToken ct)
    {
        await entry.Forgot(Request.Host.Host, HttpContext.Connection.RemoteIpAddress?.ToString(), input, English, ct);
        return Done();
    }

    /// <summary>凭单次链接重设密码。</summary>
    [AllowAnonymous, HttpPost("auth/recover")]
    public Result<bool> Recover(LinkRequest input, [FromServices] AccountLinks links)
    {
        links.Confirm(input.Token, true, input.NewPassword, Request.Host.Host);
        return Done();
    }

    /// <summary>向目标邮箱发送确认链接。</summary>
    [HttpPut("account/email")]
    public async Task<Result<bool>> Bind(EmailRequest input, CancellationToken ct)
    {
        await entry.Bind(input, English, ct);
        return Done();
    }

    /// <summary>确认邮箱归属。</summary>
    [AllowAnonymous, HttpPost("auth/confirm-email")]
    public Result<bool> Confirm(LinkRequest input, [FromServices] AccountLinks links)
    {
        links.Confirm(input.Token, false, null, Request.Host.Host);
        return Done();
    }
}
