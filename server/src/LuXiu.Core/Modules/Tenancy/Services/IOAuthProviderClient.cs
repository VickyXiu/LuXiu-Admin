namespace LuXiu.Core;

/// <summary>外部授权码登录适配器。</summary>
public interface IOAuthProviderClient
{
    /// <summary>构造公开授权地址。</summary>
    string Authorize(string type, ProviderConfig config, string state);
    /// <summary>通过服务端令牌端点及用户信息端点验证身份。</summary>
    Task<ExternalProfile> ExchangeAsync(string type, ProviderConfig config, string secret, string code, CancellationToken ct);
}
