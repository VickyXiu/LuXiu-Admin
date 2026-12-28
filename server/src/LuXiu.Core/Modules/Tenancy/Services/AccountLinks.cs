using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>投递账户确认链接。</summary>
public interface IAccountMail
{
    /// <summary>发送到指定收件人。</summary>
    Task<bool> Deliver(string address, string title, string path, CancellationToken ct);
}

/// <summary>邮箱绑定和企业账户找回。</summary>
public sealed class AccountLinks(Database db, Access access, IAccountMail mail, TimeProvider clock, RefreshTickets tickets, IConfiguration cfg, Parameters parameters)
{
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Stamp(User user) => Digest($"{user.SecurityStamp}:{user.Email}:{user.EmailVerified}");
    internal async Task Send(Store store, User user, string address, bool reset, bool english, CancellationToken ct, bool temporary = false)
    {
        var purpose = reset ? "recover" : "confirm-email";
        var now = clock.GetUtcNow().UtcDateTime;
        var token = $"{store.TenantId}." + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var link = new AccountChallenge { UserId = user.Id, Address = address, Purpose = purpose, Digest = Digest(token),
            Stamp = Stamp(user), ExpiresAt = temporary && user.TemporaryUntil.HasValue ? user.TemporaryUntil.Value
                : now.AddMinutes(cfg.SeedNumber("ParameterSeed:AccountLinkMinutes", ParameterSeed.AccountLinkMinutes, 1, 1440)) };
        store.Atomic(() =>
        {
            foreach (var old in store.Rows<AccountChallenge>().Where(c => c.UserId == user.Id && c.Purpose == purpose).ToList())
                store.Remove(old);
            store.Add(link);
            return true;
        });
        var title = reset ? english ? "Reset your password" : "重设登录密码" : english ? "Confirm email address" : "确认绑定邮箱";
        try
        {
            if (await mail.Deliver(address, title, "/" + purpose + "?token=" + token, ct)) return;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { }
        store.Remove(link);
        throw new Fault(ErrorCodes.MailUnavailable);
    }

    internal async Task Forgot(Tenant tenant, string account, bool english, CancellationToken ct)
    {
        if (tenant.Id == Store.Platform) throw Fault.Denied();
        if (!Enabled(tenant)) return;
        db.SelectTenant(tenant);
        var store = db.Context;
        if (Parameters.Resolve(db.Main, cfg, store, "auth.recovery_mode") != "EMAIL") return;
        var user = store.Rows<User>().First(u => u.Account == account && u.Status == 1 && u.EmailVerified);
        if (user == null || user.Email.Length == 0 || user.Id == tenant.AdminUserId) return;
        try { await Send(store, user, user.Email, true, english, ct); }
        catch (Fault ex) when (ex.Code == ErrorCodes.MailUnavailable)
        {
            // 匿名申请始终返回相同结果，避免通过邮件服务状态判断账号是否存在。
        }
    }

    internal Task Bind(string address, bool english, CancellationToken ct)
    {
        var user = access.User;
        var store = db.For(db.Main.Get<Tenant>(user.TenantId));
        return Send(store, user, ProfileRules.Email(Required(address, 128)), false, english, ct);
    }

    internal void Confirm(string token, bool reset, string? password, string? host)
    {
        var invalid = new Fault(ErrorCodes.LinkInvalid);
        if (string.IsNullOrEmpty(token) || token.Length > 100 || !long.TryParse(token.Split('.')[0], out var tid)
            || reset && tid == Store.Platform) throw invalid;
        var tenant = db.Main.Rows<Tenant>().First(t => t.Id == tid);
        if (tenant == null || !Enabled(tenant) || db.Main.Rows<Tenant>().Any(t => t.Host != "" && t.Host == host && t.Id != tid)) throw invalid;
        db.SelectTenant(tenant);
        var store = db.Context;
        var hash = Digest(token);
        var purpose = reset ? "recover" : "confirm-email";
        var uid = store.Atomic(() =>
        {
            var link = store.Rows<AccountChallenge>().First(c => c.Digest == hash && c.Purpose == purpose);
            if (link == null || link.ExpiresAt <= clock.GetUtcNow().UtcDateTime) throw invalid;
            var user = store.Get<User>(link.UserId);
            if (user.Status != 1 || link.Stamp != Stamp(user)) throw invalid;
            if (reset)
            {
                if (string.IsNullOrWhiteSpace(password)) throw new Fault(ErrorCodes.NewPasswordRequired);
                if (Valid(user, password)) throw new Fault(ErrorCodes.PasswordUnchanged);
                parameters.SetPassword(store, user, password, false);
                AccountLocks.Reset(store, user.Id);
                if (user.Email == link.Address) user.EmailVerified = true;
            }
            else { user.Email = link.Address; user.EmailVerified = true; }
            store.Save(user, user.Version);
            store.Remove(link);
            return user.Id;
        });
        if (reset) tickets.Invalidate(uid);
    }
}
