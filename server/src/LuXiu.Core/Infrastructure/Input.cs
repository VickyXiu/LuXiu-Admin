using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;

namespace LuXiu.Core;

/// <summary>业务输入校验和规范化。</summary>
public static class Input
{
    // The caller expression supplies only the DTO property name, never the submitted value.
    /// <summary>必须显式提交的值类型字段，允许合法的零和 false。</summary>
    public static T Present<T>(T? value, [CallerArgumentExpression(nameof(value))] string field = "") where T : struct =>
        value ?? throw new Fault(ErrorCodes.FieldRequired, ("field", Field(field)));

    private static string Field(string expression)
    {
        var name = expression.Split('.').Last();
        return Regex.IsMatch(name, "^[A-Za-z][A-Za-z0-9]*$") ? JsonNamingPolicy.CamelCase.ConvertName(name) : "value";
    }

    /// <summary>去除首尾空白并校验必填和长度。</summary>
    public static string Required(string? value, int length = 64, [CallerArgumentExpression(nameof(value))] string field = "")
    {
        var text = Optional(value, length, field);
        return text.Length == 0 ? throw new Fault(ErrorCodes.FieldRequired, ("field", Field(field))) : text;
    }

    /// <summary>规范化可选文本并校验长度。</summary>
    public static string Optional(string? value, int length, [CallerArgumentExpression(nameof(value))] string field = "")
    {
        var text = value?.Trim() ?? "";
        return text.Length > length ? throw new Fault(ErrorCodes.FieldTooLong, ("field", Field(field)), ("max", length)) : text;
    }

    /// <summary>校验业务编码中的字符。</summary>
    public static string Key(string? value, [CallerArgumentExpression(nameof(value))] string field = "")
    {
        var key = Required(value, field: field);
        if (!Regex.IsMatch(key, @"^[a-zA-Z0-9][a-zA-Z0-9_.-]*$"))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", Field(field)));
        return key;
    }

    /// <summary>校验启停状态值。</summary>
    public static int Status(int? status)
    {
        int value = Present(status);
        return value is 1 or 2 ? value : throw new Fault(ErrorCodes.StatusInvalid);
    }
    /// <summary>校验 Y 或 N 标记。</summary>
    public static string Flag(string value) => value is "Y" or "N" ? value : throw new Fault(ErrorCodes.FlagInvalid);
    /// <summary>隐藏手机号码中间部分。</summary>
    public static string Mask(string phone) => phone.Length > 7 ? phone[..3] + "****" + phone[^4..] : phone.Length == 0 ? "" : "****";
    /// <summary>判断租户是否启用且未到期。</summary>
    public static bool Enabled(IWorkspace t) => t.Status == 1 && (t.ExpireTime == null || t.ExpireTime > DateTime.UtcNow);
    /// <summary>写入密码哈希并更新安全标记，仅返回自动生成的密码。</summary>
    public static string? Password(User user, string? value, bool first, int minimum, int? score = null, int? minutes = null)
    {
        var generate = string.IsNullOrWhiteSpace(value);
        if (generate)
        {
            int length = Math.Max(minimum, 31);
            value = Convert.ToHexString(RandomNumberGenerator.GetBytes(length))[..(length - 3)] + "w9!";
        }
        if (value!.Length < minimum || value.Length > 128) throw new Fault(ErrorCodes.PasswordLengthInvalid, ("min", minimum), ("max", 128));
        if (score.HasValue && !Strong(value, score.Value)) throw new Fault(ErrorCodes.PasswordScoreInvalid, ("min", score.Value));
        user.TemporaryUntil = first && minutes.HasValue ? DateTime.UtcNow.AddMinutes(minutes.Value) : null;
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, value);
        user.MustChangePassword = first;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        return generate ? value : null;
    }
    /// <summary>核验用户密码。</summary>
    public static bool Valid(User u, string? password) =>
        password is { Length: > 0 and <= 128 } &&
        new PasswordHasher<User>().VerifyHashedPassword(u, u.PasswordHash, password) != PasswordVerificationResult.Failed;

    /// <summary>拒绝停用或已到期的租户。</summary>
    public static void CheckTenant(IWorkspace t)
    {
        if (t.Status != 1) throw new Fault(ErrorCodes.TenantDisabled);
        if (!Enabled(t)) throw new Fault(ErrorCodes.TenantExpired, ("tenantId", t.Id.ToString()));
    }
    internal static bool Strong(string value, int minimum) => minimum == 0 || Zxcvbn.Core.EvaluatePassword(value).Score >= minimum;
}
