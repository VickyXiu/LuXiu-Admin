namespace LuXiu.Core;

/// <summary>解析域名、企业选择、公开品牌与验证码，确保认证使用同一数据域。</summary>
public sealed class LoginEntryService(Database db, Access access, AuthService auth, Captchas captchas, RuntimeSettingService settings,
    RequestLimits limits, ParameterService parameters, IHttpClientFactory clients, AccountLinkService links)
{
    private static TenantChoice Choice(Tenant t) => new(t.Id, t.Code, t.Name, t.Host, t.TenantType, t.Status);

    internal TenantChoice[] Tenants(string host)
    {
        if (db.BoundTenant(host) is { } bound) return Enabled(bound) ? [Choice(bound)] : [];
        return settings.Number("branding.allow_tenant_select") == 1
            ? db.Main.Rows<Tenant>().ToList().Where(Enabled).Select(Choice).ToArray() : [];
    }

    internal Branding Brand(string requestHost, string? host, string? tenantCode)
    {
        var match = db.BoundTenant(requestHost) ?? db.BoundTenant(host);
        var t = Target(match, tenantCode);
        db.SelectTenant(t);
        bool select = match == null && settings.Number("branding.allow_tenant_select") == 1;
        return new Branding(match != null, t.Id, t.Code, t.Name, t.Logo,
            parameters.BrandTitle(t), t.ViceTitle,
            t.Watermark, t.Copyright, t.Icp, select, captchas.Enabled, select ?
                db.Main.Rows<Tenant>().ToList().Where(Enabled).Select(Choice).ToArray() : t is Tenant current ? [Choice(current)] : [])
        {
            LoginBackground = t.LoginBackground,
            CaptchaMode = captchas.Mode,
            SiteKey = captchas.External ? settings.Text("captcha.site_key") : null
        };
    }

    private IWorkspace Target(Tenant? match, string? code, long? id = null)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (match != null && match.Code != code) throw new Fault(ErrorCodes.TenantHostMismatch);
            var selected = db.Main.Rows<Tenant>().First(t => t.Code == code) ?? throw Fault.Missing();
            if (id.HasValue && selected.Id != id) throw new Fault(ErrorCodes.TenantHostMismatch);
            return selected;
        }
        return match ?? db.Workspace(id ?? Store.System);
    }

    // 签发策略和动作使用同一个请求作用域。两者均显式选择企业，正常路径只查询一次。
    private (string Host, string? Code)? captchaTarget;

    internal RuntimeSettingService PrepareCaptcha(string host, string? tenantCode)
    {
        if (captchaTarget != (host, tenantCode))
        {
            db.SelectTenant(Target(db.BoundTenant(host), tenantCode));
            captchaTarget = (host, tenantCode);
        }
        return settings;
    }

    internal CaptchaImage Captcha(string host, string? tenantCode)
    {
        PrepareCaptcha(host, tenantCode);
        return captchas.Issue();
    }

    internal CaptchaPass Verify(string host, CaptchaVerification input, string? tenantCode)
    {
        db.SelectTenant(Target(db.BoundTenant(host), tenantCode));
        return captchas.Verify(input);
    }

    internal async Task<LoginResult> Login(string host, LoginRequest input, CancellationToken ct)
    {
        var match = db.BoundTenant(host);
        if (match != null && input.TenantId is long requested && requested != match.Id) throw new Fault(ErrorCodes.TenantHostMismatch);
        var target = Target(match, input.TenantCode, input.TenantId);
        db.SelectTenant(target);
        await captchas.Check(input, clients, ct);
        return auth.Login(input, target);
    }

    internal TenantChoice[] Switchable() =>
        db.Main.Rows<Tenant>().ToList().Where(t => Enabled(t) && access.CanEnter(t.Id)).Select(Choice).ToArray();

    internal async Task Forgot(string host, string? address, ForgotRequest input, bool english, CancellationToken ct)
    {
        await limits.Issue(settings, "forgot:" + address, ct);
        if (db.BoundTenant(host) is { } t && t.Id != input.TenantId) throw Fault.Denied();
        if (input.TenantId == Store.System) throw Fault.Denied();
        await links.Forgot(db.Main.Get<Tenant>(input.TenantId), Required(input.Account, 64), english, ct);
    }

    internal async Task Bind(EmailRequest input, bool english, CancellationToken ct)
    {
        await limits.Issue(settings, "mail:" + access.User.Id, ct);
        await links.Bind(input.Email, english, ct);
    }

    internal IWorkspace ContextTenant(string requestHost, string? host, long? tenantId, string? tenantCode)
    {
        if (access.Tenant != null) return access.Tenant;
        IWorkspace? tenant = db.BoundTenant(requestHost) ?? db.BoundTenant(host);
        if (tenant == null && !string.IsNullOrWhiteSpace(tenantCode))
            tenant = db.Main.Rows<Tenant>().First(t => t.Code == tenantCode) ?? throw Fault.Missing();
        tenant ??= db.Workspace(tenantId ?? Store.System);
        db.SelectTenant(tenant);
        return tenant;
    }
}
