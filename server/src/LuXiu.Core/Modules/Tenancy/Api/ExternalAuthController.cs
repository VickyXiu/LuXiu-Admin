using Microsoft.AspNetCore.Authorization;

/// <summary>匿名外部登录及已登录账号的身份绑定。</summary>
[Route("api/v1")]
[ResponseCache(NoStore = true)]
public sealed class ExternalAuthController(ExternalAuthService accounts) : Api
{
    private string? Address => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>按租户域名或编码查询可使用的登录入口。</summary>
    [AllowAnonymous, HttpGet("auth/providers")]
    public Result<ProviderOptions> Providers(string? tenantCode) => Send(accounts.Options(Request.Host.Host, tenantCode));

    /// <summary>验证目录身份，按账号设置返回动态口令挑战或登录会话。</summary>
    [AllowAnonymous, HttpPost("auth/ldap")]
    public async Task<Result<SignInResult>> LdapLogin(LdapLoginInput input, CancellationToken ct) => Send(await accounts.LoginDirectory(Request.Host.Host, Address, input, ct));

    /// <summary>开始授权。绑定时须携带登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/oauth/{providerId:long}/authorize")]
    public async Task<Result<AuthorizationLink>> Authorize(long providerId, AuthorizeInput? input = null, CancellationToken ct = default) =>
        Send(await accounts.Authorize(Request.Host.Host, Address, providerId, input, User, ct));

    /// <summary>单次消费授权状态。登录时按需验证动态口令，绑定时须携带原登录令牌。</summary>
    [AllowAnonymous, HttpPost("auth/oauth/{providerId:long}/callback")]
    public async Task<Result<CallbackResult>> OAuthCallback(long providerId, CallbackInput input, CancellationToken ct) =>
        Send(await accounts.Finish(Request.Host.Host, providerId, input, User, ct));

    /// <summary>为本人绑定已验证的目录身份。</summary>
    [HttpPost("account/bindings/ldap")]
    public async Task<Result<UserIdentity>> BindDirectory(LdapLoginInput input, CancellationToken ct) => Send(await accounts.BindDirectory(Address, input, ct));

    /// <summary>查看本人已绑定的外部身份。</summary>
    [HttpGet("account/bindings")]
    public Result<List<UserIdentity>> Bindings() => Send(accounts.Bindings());

    /// <summary>解除本人的一条外部身份绑定。</summary>
    [HttpDelete("account/bindings/{id:long}")]
    public Result<bool> Unbind(long id) => Send(accounts.Unbind(id));
}
