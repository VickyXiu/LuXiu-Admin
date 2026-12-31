namespace LuXiu.Core;

/// <summary>目录服务的探活及身份校验。</summary>
public interface ILdapAuthenticator
{
    /// <summary>验证目录绑定及搜索根。</summary>
    Task<bool> TestAsync(ProviderConfig config, string secret, CancellationToken ct);
    /// <summary>按不可变目录标识返回已验证的用户。</summary>
    Task<ExternalProfile?> AuthenticateAsync(ProviderConfig config, string secret, string account, string password, CancellationToken ct);
}
