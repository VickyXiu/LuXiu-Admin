using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

/// <summary>身份认证与个人账户接口。</summary>
[Route("api/v1")]
public sealed class AuthController(LoginEntryService entry, AuthService auth, SignInService signIn) : Api
{
    /// <summary>按请求域名返回企业或宿主的登录品牌与验证码策略。</summary>
    [AllowAnonymous, HttpGet("auth/tenant-branding")]
    public Result<Branding> Brand() => Send(entry.Brand(Request.Host.Host));

    /// <summary>获取一次性图形验证码或 ALTCHA v2 离线挑战。</summary>
    /// <param name="tenantCode">企业编码，须与校验和登录请求的企业一致。</param>
    [AllowAnonymous, HttpGet("auth/captcha"), EnableRateLimiting("captcha")]
    public Result<CaptchaImage> Captcha(string? tenantCode) => Send(entry.Captcha(Request.Host.Host, tenantCode));

    /// <summary>校验 ALTCHA v2 一次性载荷，换取仅供本次登录使用的通行码。</summary>
    /// <param name="input">挑战标识与离线组件生成的完整 Base64 载荷。</param>
    /// <param name="tenantCode">签发挑战时选择的企业编码。</param>
    [AllowAnonymous, HttpPost("auth/captcha/verify"), RequestSizeLimit(20 * 1024)]
    public Result<CaptchaPass> Verify(CaptchaVerification input, [FromQuery] string? tenantCode) => Send(entry.Verify(Request.Host.Host, input, tenantCode));

    /// <summary>轮换刷新令牌并签发新访问令牌。</summary>
    [AllowAnonymous, HttpPost("auth/refresh")]
    public Result<TokenPair> Refresh(RefreshRequest? input) => Send(auth.Refresh(input?.RefreshToken));

    /// <summary>按登录账号或邮箱识别归属并验证密码，按需返回下一步验证信息。</summary>
    [AllowAnonymous, HttpPost("auth/login")]
    public async Task<Result<SignInResult>> Login(LoginRequest input) => Send(await entry.Login(Request.Host.Host, input, HttpContext.RequestAborted));

    /// <summary>使用一次性选企凭证，在已通过密码验证的归属中选择一个。</summary>
    [AllowAnonymous, HttpPost("auth/login/select-tenant")]
    public Result<SignInResult> SelectTenant(SelectTenantRequest input) => Send(signIn.SelectTenant(input));

    /// <summary>凭一次性登录凭证和六位动态口令完成二次验证。</summary>
    [AllowAnonymous, HttpPost("auth/login/verify-totp")]
    public async Task<Result<SignInResult>> VerifyTotp(VerifyTotpRequest input, CancellationToken ct) =>
        Send(await signIn.VerifyTotp(input, ct));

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
    /// <summary>按账号或邮箱申请企业账户重设链接，不披露账号或企业是否存在。</summary>
    [AllowAnonymous, HttpPost("auth/forgot")]
    public async Task<Result<bool>> Forgot(ForgotRequest input, CancellationToken ct)
    {
        await entry.Forgot(Request.Host.Host, HttpContext.Connection.RemoteIpAddress?.ToString(), input, English, ct);
        return Done();
    }

    /// <summary>凭单次链接重设密码。</summary>
    [AllowAnonymous, HttpPost("auth/recover")]
    public Result<bool> Recover(LinkRequest input, [FromServices] AccountLinkService links)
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
    public Result<bool> Confirm(LinkRequest input, [FromServices] AccountLinkService links)
    {
        links.Confirm(input.Token, false, null, Request.Host.Host);
        return Done();
    }
}
