using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>开放接口签名串、请求时效和签名校验。</summary>
public static class SignatureRules
{
    /// <summary>约束 Unix 秒时间戳和一次性请求随机串。</summary>
    public static void Validate(string timestamp, string nonce, long now)
    {
        if (!long.TryParse(timestamp, System.Globalization.NumberStyles.None, null, out var time)
            || time < now - 300 || time > now + 300) throw new Fault(ErrorCodes.OpenTimestamp);
        if (nonce.Length is 0 or > 128 || nonce.Any(c => c < 33 || c > 126 || c == ','))
            throw new Fault(ErrorCodes.OpenInvalid);
    }

    /// <summary>对原始路径、查询串和请求体摘要验签，签名按固定时间比较。</summary>
    public static bool Matches(string secret, string method, string target, string timestamp, string nonce,
        byte[] bodyHash, string signature)
    {
        if (signature.Length != 64 || !signature.All(Uri.IsHexDigit)) return false;
        var canonical = string.Join("\n", method, target, timestamp, nonce, Convert.ToHexStringLower(bodyHash));
        var actual = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical));
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(signature));
    }
}
