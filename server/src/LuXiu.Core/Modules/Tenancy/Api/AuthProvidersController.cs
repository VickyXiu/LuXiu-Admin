/// <summary>当前租户认证集成设置。</summary>
[Route("api/v1/auth-providers")]
[ResponseCache(NoStore = true)]
public sealed class AuthProvidersController(AuthProviderService providers) : Api
{
    /// <summary>列出认证源，密钥只返回掩码。</summary>
    [HttpGet]
    public Result<List<AuthProvider>> List()
    {
        providers.Require(false);
        return Send(providers.List());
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
        return Send(await providers.Check(id, English, ct));
    }
}
