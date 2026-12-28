using Microsoft.AspNetCore.Authorization;

/// <summary>身份认证与个人账户接口。</summary>
[Route("api/v1")]
public sealed class AuthController(Database db, Access access, AuthService auth, Captchas captchas, PlatformSettings settings, CaptchaWindow issuance, Parameters parameters) : Api
{
    private static TenantChoice Choice(Tenant t) => new(t.Id, t.Code, t.Name, t.Host, t.IsPlatform, t.TenantType, t.Status);
    private Tenant? Match(string host)
    {
        var name = host.Split(':')[0].Trim().ToLowerInvariant();
        return name.Length == 0 ? null : db.Main.Rows<Tenant>().First(t => t.Host == name);
    }

    /// <summary>按访问域名获取租户品牌、选项与验证码开关。</summary>
    [AllowAnonymous, HttpGet("auth/tenant-branding")]
    public Result<Branding> Brand(string? host, string? tenantCode)
    {
        var match = Match(host ?? Request.Host.Host);
        var t = Target(match, tenantCode);
        db.SelectTenant(t);
        bool select = match == null && settings.Number("branding.allow_tenant_select") == 1;
        return Send(new Branding(match != null, t.Id, t.Code, t.Name, t.Logo,
            parameters.BrandTitle(t), t.ViceTitle,
            t.Watermark, t.Copyright, t.Icp, select, captchas.Enabled, select ?
                db.Main.Rows<Tenant>().ToList().Where(Enabled).Select(Choice).ToArray() : [Choice(t)])
        {
            IsPlatform = t.IsPlatform, LoginBackground = t.LoginBackground,
            CaptchaMode = captchas.Mode,
            SiteKey = captchas.External ? settings.Text("captcha.site_key") : null
        });
    }

    private Tenant Target(Tenant? match, string? code)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (match != null && match.Code != code) throw new Fault(ErrorCodes.TenantHostMismatch);
            return db.Main.Rows<Tenant>().First(t => t.Code == code) ?? throw Fault.Missing();
        }
        return match ?? db.Main.Get<Tenant>(Store.Platform);
    }

    /// <summary>获取一次性图形验证码。</summary>
    [AllowAnonymous, HttpGet("auth/captcha")]
    public Result<CaptchaImage> Captcha(string? tenantCode)
    {
        db.SelectTenant(Target(Match(Request.Host.Host), tenantCode));
        issuance.Accept(settings, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "local");
        return Send(captchas.Issue());
    }

    /// <summary>一次性校验滑块轨迹，换取登录凭证。</summary>
    [AllowAnonymous, HttpPost("auth/captcha/verify"), RequestSizeLimit(96 * 1024)]
    public Result<CaptchaPass> Verify(CaptchaVerification input, [FromQuery] string? tenantCode)
    {
        db.SelectTenant(Target(Match(Request.Host.Host), tenantCode));
        return Send(captchas.Verify(input));
    }

    /// <summary>轮换刷新令牌并签发新访问令牌。</summary>
    [AllowAnonymous, HttpPost("auth/refresh")]
    public Result<TokenPair> Refresh(RefreshRequest? input) => Send(auth.Refresh(input?.RefreshToken));

    /// <summary>验证账号并签发登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/login")]
    public async Task<Result<LoginResult>> Login(LoginRequest input, [FromServices] IHttpClientFactory clients)
    {
        var match = Match(Request.Host.Host);
        if (match != null && input.TenantId is long requested && requested != match.Id) throw new Fault(ErrorCodes.TenantHostMismatch);
        var target = match ?? db.Main.Get<Tenant>(input.TenantId ?? Store.Platform);
        db.SelectTenant(target);
        await captchas.Check(input, clients, HttpContext.RequestAborted);
        return Send(auth.Login(input, target));
    }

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
    public Result<TenantChoice[]> Switchable() =>
        Send(db.Main.Rows<Tenant>().ToList().Where(t => Enabled(t) && access.CanEnter(t.Id)).Select(Choice).ToArray());

    /// <summary>切换租户并换发令牌。</summary>
    [HttpPost("auth/change-tenant")]
    public Result<LoginResult> ChangeTenant(SwitchRequest input)
    {
        if (!access.CanSwitch || !access.CanEnter(input.TenantId)) throw new Fault(ErrorCodes.TenantSwitchForbidden);
        access.Load(access.Origin, db.Main.Get<Tenant>(input.TenantId));
        return Send(auth.Issue());
    }

    /// <summary>复核工位锁屏密码，保留当前会话与令牌。</summary>
    [HttpPost("account/verify-password")]
    public Result<bool> VerifyPassword(VerifyPasswordRequest input)
    {
        auth.VerifyPassword(input.Password);
        return Done();
    }

    /// <summary>修改本人密码并换发令牌。</summary>
    [HttpPut("account/password")]
    public Result<LoginResult> ChangePassword(PasswordRequest input)
    {
        var user = access.User;
        if (!user.MustChangePassword && !Valid(user, input.OldPassword)) throw new Fault(ErrorCodes.CurrentPasswordInvalid);
        if (string.IsNullOrWhiteSpace(input.NewPassword)) throw new Fault(ErrorCodes.NewPasswordRequired);
        if (Valid(user, input.NewPassword)) throw new Fault(ErrorCodes.PasswordUnchanged);
        parameters.SetPassword(db.For(db.Main.Get<Tenant>(user.TenantId)), user, input.NewPassword, false);
        db.For(db.Main.Get<Tenant>(user.TenantId)).Save(user, user.Version);
        access.Load(access.Origin, access.Tenant);
        return Send(auth.Issue());
    }
    /// <summary>发送企业账户重设链接。</summary>
    [AllowAnonymous, HttpPost("auth/forgot")]
    public async Task<Result<bool>> Forgot(ForgotRequest input, [FromServices] AccountLinks links, CancellationToken ct)
    {
        issuance.Accept(settings, "forgot:" + HttpContext.Connection.RemoteIpAddress);
        if (Match(Request.Host.Host) is { } t && t.Id != input.TenantId) throw Fault.Denied();
        await links.Forgot(db.Main.Get<Tenant>(input.TenantId), Required(input.Account, 64), English, ct);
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
    public async Task<Result<bool>> Bind(EmailRequest input, [FromServices] AccountLinks links, CancellationToken ct)
    {
        issuance.Accept(settings, "mail:" + access.User.Id);
        await links.Bind(input.Email, English, ct);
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
