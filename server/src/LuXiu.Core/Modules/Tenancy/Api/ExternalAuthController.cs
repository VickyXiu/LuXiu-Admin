using Microsoft.AspNetCore.Authorization;

/// <summary>匿名外部登录及已登录账号的身份绑定。</summary>
[Route("api/v1")]
[ResponseCache(NoStore = true)]
public sealed class ExternalAuthController(ExternalAccounts accounts, AuthService auth, Access access,
    CaptchaWindow window, PlatformSettings settings) : Api
{
    private Tenant Resolve(string? code) => accounts.Resolve(Request.Host.Host, code);
    private void Limit(string action) => window.Accept(settings, action + ":" + HttpContext.Connection.RemoteIpAddress);

    /// <summary>按租户域名或编码查询可使用的登录入口。</summary>
    [AllowAnonymous, HttpGet("auth/providers")]
    public Result<ProviderOptions> Providers(string? tenantCode) => Send(accounts.Available(Resolve(tenantCode)));

    /// <summary>验证目录身份并签发会话。</summary>
    [AllowAnonymous, HttpPost("auth/ldap")]
    public async Task<Result<LoginResult>> LdapLogin(LdapLoginInput input, CancellationToken ct)
    {
        var tenant = Resolve(input.TenantCode);
        Limit("ldap");
        return Send(await accounts.DirectoryLogin(tenant, input, ct));
    }

    /// <summary>开始授权。绑定时须携带登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/oauth/{providerId:long}/authorize")]
    public Result<AuthorizationLink> Authorize(long providerId, AuthorizeInput? input = null)
    {
        if (input?.Bind != true)
        {
            var target = Resolve(input?.TenantCode);
            Limit("authorize");
            return Send(accounts.Start(target, providerId, null));
        }
        auth.Authenticate(User);
        RequireOwnAccount();
        if (access.User.MustChangePassword || access.Origin.MustChangePassword) throw new Fault(ErrorCodes.PasswordChangeRequired);
        var tenant = accounts.Resolve(Request.Host.Host, input.TenantCode, access.Tenant.Id);
        Limit("authorize");
        return Send(accounts.Start(tenant, providerId, User.FindFirst("sid")?.Value ?? throw Fault.Login()));
    }

    /// <summary>单次消费授权状态。绑定时须携带原登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/oauth/{providerId:long}/callback")]
    public async Task<Result<CallbackResult>> OAuthCallback(long providerId, CallbackInput input, CancellationToken ct) =>
        Send(await accounts.Finish(Request.Host.Host, providerId, input, User, ct));

    /// <summary>为本人绑定已验证的目录身份。</summary>
    [HttpPost("account/bindings/ldap")]
    public async Task<Result<UserIdentity>> BindDirectory(LdapLoginInput input, CancellationToken ct)
    {
        RequireOwnAccount();
        Limit("ldap");
        return Send(await accounts.BindDirectory(input, ct));
    }

    private void RequireOwnAccount()
    {
        if (access.User.TenantId != access.Tenant.Id) throw Fault.Denied();
    }

    /// <summary>查看本人已绑定的外部身份。</summary>
    [HttpGet("account/bindings")]
    public Result<List<UserIdentity>> Bindings()
    {
        RequireOwnAccount();
        var uid = access.User.Id;
        var bindings = access.Current.Rows<UserIdentity>().Where(x => x.UserId == uid).ToList();
        foreach (var item in bindings)
            item.ExternalName = UserIdentity.NameForDisplay(item.ExternalId, item.ExternalName) ?? "";
        return Send(bindings);
    }

    /// <summary>解除本人的一条外部身份绑定。</summary>
    [HttpDelete("account/bindings/{id:long}")]
    public Result<bool> Unbind(long id)
    {
        RequireOwnAccount();
        var tenant = access.Tenant.Id;
        var uid = access.User.Id;
        if (access.Current.Db.Deleteable<UserIdentity>().Where(x => x.Id == id && x.TenantId == tenant && x.UserId == uid)
            .ExecuteCommand() != 1) throw Fault.Missing();
        return Done();
    }
}
