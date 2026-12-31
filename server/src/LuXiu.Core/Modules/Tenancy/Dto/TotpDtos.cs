using System.ComponentModel.DataAnnotations;

/// <summary>本人动态口令启用状态。</summary>
public sealed record TotpStatus([Required] bool Enabled);

/// <summary>临时绑定信息。仅在本次设置时返回，五分钟内完成验证后生效。</summary>
/// <param name="Secret">供本人手工录入的 Base32 密钥，不得记录或缓存。</param>
/// <param name="OtpauthUri">仅供本地生成验证器二维码的 otpauth 地址。</param>
/// <param name="Issuer">签发方。</param>
/// <param name="AccountName">验证器显示的账号名。</param>
public sealed record TotpSetup([Required] string Secret, [Required] string OtpauthUri, [Required] string Issuer, [Required] string AccountName)
{
    /// <summary>诊断信息不包含密钥或绑定地址。</summary>
    public override string ToString() => nameof(TotpSetup);
}

/// <summary>本人启用或关闭动态口令，需要当前密码和六位动态口令。</summary>
/// <param name="CurrentPassword">本人当前密码。</param>
/// <param name="Code">验证器显示的六位数字，保留前导零。</param>
public sealed record TotpChange([Required, MaxLength(128)] string CurrentPassword, [Required] string Code);

/// <summary>使用已通过首步验证的单次凭证和六位动态口令完成登录。</summary>
/// <param name="TwoFactorToken">登录返回的一次性凭证，有效期 120 秒。</param>
/// <param name="Code">验证器显示的六位数字，保留前导零。</param>
public sealed record VerifyTotpRequest([Required] string TwoFactorToken, [Required] string Code);
