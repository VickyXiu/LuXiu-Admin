using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using OtpNet;

namespace LuXiu.Core;

/// <summary>本人动态口令设置及登录校验。临时绑定只属于发起设置的会话。</summary>
public sealed class TotpService(Access access, AuthService auth, ISessions sessions, TimeProvider clock,
    IDataProtectionProvider protection, RequestLimits limits, IConfiguration cfg)
{
    private static readonly TimeSpan EnrollmentLifetime = TimeSpan.FromMinutes(5);
    private static readonly VerificationWindow Window = new(previous: 1, future: 0);
    private sealed record Enrollment(long Expires, string Secret);
    private static Fault Invalid() => new(ErrorCodes.RequestError, ("reason", "TOTP_INVALID"), ("field", "code"));
    private static Fault Expired() => new(ErrorCodes.RequestError, ("reason", "TOTP_SETUP_EXPIRED"));

    private User Self()
    {
        if (access.OriginId != access.Tenant.Id || access.Origin.Id != access.User.Id) throw Fault.Denied();
        return access.Origin;
    }

    private string SetupKey(User user) => $"totp:setup:{user.TenantId}:{user.Id}:{auth.CurrentSessionId}:{user.Version}";
    private IDataProtector SecretProtector(User user) =>
        protection.CreateProtector("LuXiu.Totp.Secret.v1", user.TenantId.ToString(), user.Id.ToString());

    internal TotpStatus Status() => new(Self().TotpEnabled);

    internal async Task<TotpSetup> Setup(CancellationToken ct)
    {
        var user = Self();
        if (user.TotpEnabled) throw Fault.Conflict();
        await Limit(access.Current, user, "setup", ct);
        var key = SetupKey(user);
        var bytes = KeyGeneration.GenerateRandomKey(20);
        var secret = Base32Encoding.ToString(bytes);
        CryptographicOperations.ZeroMemory(bytes);
        var pending = new Enrollment((clock.GetUtcNow() + EnrollmentLifetime).ToUnixTimeSeconds(), secret);
        sessions.SaveChallenge(key, protection.CreateProtector("LuXiu.Totp.Setup.v1", key)
            .Protect(JsonSerializer.Serialize(pending)), EnrollmentLifetime);
        const string issuer = "LuXiu";
        var account = user.TenantId == Store.System ? user.Account : $"{user.Account}@{access.Tenant.Code}";
        return new(secret, new OtpUri(OtpType.Totp, secret, account, issuer).ToString(), issuer, account);
    }

    internal async Task<TotpStatus> Change(TotpChange input, bool enable, CancellationToken ct)
    {
        var user = Self();
        if (user.TotpEnabled == enable) throw Fault.Conflict();
        auth.VerifyPassword(input.CurrentPassword);
        var store = access.Current;
        if (enable)
        {
            await Limit(store, user, "enable", ct);
            var key = SetupKey(user);
            var encrypted = sessions.TakeChallenge(key) ?? throw Expired();
            Enrollment setup;
            try
            {
                var raw = protection.CreateProtector("LuXiu.Totp.Setup.v1", key).Unprotect(encrypted);
                setup = JsonSerializer.Deserialize<Enrollment>(raw) ?? throw Expired();
            }
            catch (CryptographicException) { throw Expired(); }
            catch (JsonException) { throw Expired(); }
            if (setup.Expires <= clock.GetUtcNow().ToUnixTimeSeconds()) throw Expired();
            var step = Match(setup.Secret, input.Code);
            UserService.ChangeTotp(store, user, SecretProtector(user).Protect(setup.Secret), step);
        }
        else
        {
            await Verify(store, user, input.Code, ct, disabling: true);
            UserService.ChangeTotp(store, user, null, null);
        }
        return new(user.TotpEnabled);
    }

    internal async Task Verify(Store store, User user, string code, CancellationToken ct, bool disabling = false)
    {
        if (!user.TotpEnabled || store.Owner != user.TenantId || user.EncryptedTotpSecret == null) throw Fault.Login();
        await Limit(store, user, disabling ? "disable" : "verify", ct);
        string secret;
        try { secret = SecretProtector(user).Unprotect(user.EncryptedTotpSecret); }
        catch (CryptographicException) { throw Invalid(); }
        if (!UserService.ConsumeTotp(store, user, Match(secret, code))) throw Invalid();
    }

    private ValueTask Limit(Store store, User user, string purpose, CancellationToken ct) =>
        limits.Totp(store.Owner, user.Id, purpose, ParameterService.LockLimits(store, cfg).Attempts, ct);

    private long Match(string secret, string code)
    {
        if (code is not { Length: 6 } || !code.All(char.IsAsciiDigit)) throw Invalid();
        var bytes = Base32Encoding.ToBytes(secret);
        try
        {
            if (!new Totp(bytes).VerifyTotp(clock.GetUtcNow().UtcDateTime, code, out var step, Window)) throw Invalid();
            return step;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
