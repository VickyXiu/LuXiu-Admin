using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>认证源配置。密钥为空或六个星号时保留原密文。
/// OIDC 的 configJson 要求 issuer、clientId、redirectUri 和包含 openid 的 scope。默认通过发现文档读取端点及公钥，
/// 可用 metadataAddress 指定发现地址。离线模式提供 jwks 公钥对象、authorizeUrl、tokenUrl，可选 userInfoUrl。</summary>
public record ProviderInput(string ProviderType, string Code, string Name, string ConfigJson, string? Secret = null,
    string? Icon = null, [Required] bool? Enabled = null, [Required] int? SortNo = null, string? Remark = null, int? Version = null);

/// <summary>连通性检查结果。</summary>
public record ProviderCheck(bool Ok, string Message);

/// <summary>允许公开的登录入口。</summary>
public record ProviderChoice(long Id, string Code, string Name, string ProviderType, string Icon);

/// <summary>已启用的登录入口。</summary>
public record ProviderOptions(ProviderChoice[] Providers);

/// <summary>域登录请求。</summary>
public record LdapLoginInput(long ProviderId, string Account, string Password, string? TenantCode = null);

/// <summary>发起外部认证或本人绑定。</summary>
public record AuthorizeInput(string? TenantCode = null, bool Bind = false);

/// <summary>外部授权地址和单次状态。</summary>
public record AuthorizationLink(string AuthorizeUrl, string State);

/// <summary>外部授权回调。</summary>
public record CallbackInput(string Code, string State);

/// <summary>登录时按需返回单次动态口令验证凭证，验证全部完成后才签发令牌。绑定时仅返回绑定结果。</summary>
public record CallbackResult(bool Bound, UserIdentity? Binding = null, string? AccessToken = null, string? RefreshToken = null,
    int? ExpiresIn = null, int? RefreshExpiresIn = null, MeInfo? User = null,
    bool RequiresTwoFactor = false, string? TwoFactorToken = null);

/// <summary>适配器验证后的外部身份。</summary>
public record ExternalProfile(string ExternalId, string Account, string Name, string? Email = null);
