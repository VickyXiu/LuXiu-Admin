/// <summary>当前租户认证集成设置。</summary>
[Route("api/v1/auth-providers")]
[ResponseCache(NoStore = true)]
public sealed class AuthProvidersController(Access access, AuthProviders providers, Database db, ILdapAuthenticator ldap) : Api
{
    /// <summary>列出认证源，密钥只返回掩码。</summary>
    [HttpGet]
    public Result<List<AuthProvider>> List()
    {
        providers.Require(false);
        return Send(access.Current.Rows<AuthProvider>().OrderBy(p => p.SortNo).OrderBy(p => p.Id).ToList());
    }

    /// <summary>创建认证源。</summary>
    [HttpPost]
    public Result<AuthProvider> Create(ProviderInput input)
    {
        providers.Require(true);
        return Send(providers.Save(null, input));
    }

    /// <summary>按版本保存认证源。</summary>
    [HttpPut("{id:long}")]
    public Result<AuthProvider> Update(long id, ProviderInput input)
    {
        providers.Require(true);
        return Send(providers.Save(id, input));
    }

    /// <summary>按版本删除尚无身份绑定的认证源。</summary>
    [HttpDelete("{id:long}")]
    public Result<bool> Remove(long id, [FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] int version)
    {
        providers.Require(true);
        providers.Remove(id, version);
        return Done();
    }

    /// <summary>检查目录连接或第三方授权参数完整性。</summary>
    [HttpPost("{id:long}/test")]
    public async Task<Result<ProviderCheck>> Test(long id, CancellationToken ct)
    {
        providers.Require(true);
        var row = access.Current.Get<AuthProvider>(id);
        bool ok;
        var directory = row.ProviderType == "LDAP";
        try
        {
            var config = ProviderConfig.Parse(row.ProviderType, row.ConfigJson);
            var secret = row.HasSecret ? db.Unprotect(row.SecretCipher) : "";
            ok = directory ? await ldap.TestAsync(config, secret, ct) : secret.Length > 0;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { ok = false; }
        var message = !ok ? (English ? "Provider check failed." : "认证源检查失败。")
            : directory ? (English ? "Directory connection verified." : "目录连接成功。")
            : (English ? "Authorization settings are complete." : "授权配置完整。");
        return Send(new ProviderCheck(ok, message));
    }
}
