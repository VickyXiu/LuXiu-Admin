using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

/// <summary>敏感配置值保护。</summary>
public sealed class SecretValueService(IDataProtectionProvider protection)
{
    /// <summary>判断是否保留原有密文。</summary>
    public static bool Keep(string? input) => string.IsNullOrWhiteSpace(input) || input == "******";
    /// <summary>按写入时的用途读取受保护配置，仅用于服务端投递。</summary>
    public string Reveal(string purpose, string ciphertext) =>
        protection.CreateProtector("LuXiu.Configuration.v1", purpose).Unprotect(ciphertext);

    /// <summary>加密保存敏感值。</summary>
    public string Protect(string purpose, string? input, string previous)
        => Keep(input) ? previous : protection.CreateProtector("LuXiu.Configuration.v1", purpose).Protect(input!);
}
