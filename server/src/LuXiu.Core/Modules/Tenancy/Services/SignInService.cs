using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>验密前不公开企业目录。只为已通过全部认证的账号创建会话。</summary>
public sealed class SignInService(AuthService auth, AccountDirectoryService directory, AccountLockService locks,
    Database db, TotpService totp, ISessions sessions, IDataProtectionProvider protection, IHttpContextAccessor http, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(120);
    private sealed record Target(long TenantId, long UserId, int Version, string Stamp);
    private sealed record Pending(long Expires, Target[] Targets);

    internal SignInResult Password(LoginRequest input, IWorkspace? target, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Account) || input.Password is not { Length: > 0 and <= 128 })
            throw new Fault(ErrorCodes.LoginFailed);
        var candidates = directory.Candidates(input.Account, target).ToArray();
        if (candidates.Length == 1) auth.SetRequestTenant(candidates[0].Tenant.Id);
        List<(IWorkspace Tenant, User User)> accepted;
        try { accepted = locks.Match(candidates, input.Password, ct); }
        catch (Fault failure) when (target == null && failure.Code == ErrorCodes.LoginFailed)
        {
            // 统一入口的失败详情也不能区分“账号不存在”和“有唯一归属但密码错误”。
            throw new Fault(ErrorCodes.LoginFailed);
        }
        if (accepted.Count == 1) return Continue(accepted[0].Tenant, accepted[0].User);
        // 同企业内若邮箱同时指向多个账号，企业标识无法区分身份，不允许任选其一。
        if (accepted.DistinctBy(x => x.Tenant.Id).Count() != accepted.Count) throw new Fault(ErrorCodes.LoginFailed);
        return new SignInResult
        {
            RequiresTenantSelection = true,
            SelectionToken = Issue("selection", accepted),
            TenantChoices = accepted.Select(x => new SignInChoice(x.Tenant.Id, x.Tenant.Code, x.Tenant.Name)).ToArray()
        };
    }

    internal SignInResult SelectTenant(SelectTenantRequest input)
    {
        var (tenant, user) = Consume("selection", input.SelectionToken, input.TenantId ?? throw Fault.Login());
        return Continue(tenant, user);
    }

    internal SignInResult Continue(IWorkspace tenant, User user)
    {
        auth.SetRequestTenant(tenant.Id);
        if (user.TotpEnabled)
            return new SignInResult { RequiresTwoFactor = true, TwoFactorToken = Issue("totp", [(tenant, user)]) };
        return SignInResult.Signed(auth.CompleteLogin(tenant, user));
    }

    internal async Task<SignInResult> VerifyTotp(VerifyTotpRequest input, CancellationToken ct)
    {
        var (tenant, user) = Consume("totp", input.TwoFactorToken);
        await totp.Verify(db.For(tenant), user, input.Code, ct);
        return SignInResult.Signed(auth.CompleteLogin(tenant, user));
    }

    private string Issue(string stage, IEnumerable<(IWorkspace Tenant, User User)> identities)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var key = Key(stage, token);
        var pending = new Pending((clock.GetUtcNow() + Lifetime).ToUnixTimeSeconds(),
            identities.Select(x => new Target(x.Tenant.Id, x.User.Id, x.User.Version,
                Session.ComputeStamp(x.Tenant, x.Tenant, x.User, x.User))).ToArray());
        sessions.SaveChallenge(key, Protector(key).Protect(JsonSerializer.Serialize(pending)), Lifetime);
        return token;
    }

    private (IWorkspace Tenant, User User) Consume(string stage, string token, long? selected = null)
    {
        if (token is not { Length: 64 }) throw Fault.Login();
        var key = Key(stage, token);
        // 先原子取出再检查客户端和目标。即便越权、失败或并发，也不能重复消费。
        var raw = sessions.TakeChallenge(key) ?? throw Fault.Login();
        Pending pending;
        try { pending = JsonSerializer.Deserialize<Pending>(Protector(key).Unprotect(raw)) ?? throw Fault.Login(); }
        catch (CryptographicException) { throw Fault.Login(); }
        catch (JsonException) { throw Fault.Login(); }
        var now = clock.GetUtcNow();
        if (pending.Expires <= now.ToUnixTimeSeconds()) throw Fault.Login();
        var target = pending.Targets.SingleOrDefault(x => selected == null || x.TenantId == selected) ?? throw Fault.Login();
        IWorkspace tenant;
        try { tenant = db.Workspace(target.TenantId); }
        catch (Fault e) when (e.Status == 404) { throw Fault.Login(); }
        if (!Enabled(tenant) || db.BoundTenant(http.HttpContext!.Request.Host.Host) is { } bound && bound.Id != tenant.Id)
            throw Fault.Login();
        var user = UserService.LoginAccount(db.For(tenant), target.UserId) ?? throw Fault.Login();
        if (user.TenantId != tenant.Id || user.Version != target.Version || Session.ComputeStamp(tenant, tenant, user, user) != target.Stamp ||
            user.LockedUntil > now.UtcDateTime || user.WaitUntil > now.UtcDateTime ||
            user.MustChangePassword && user.TemporaryUntil <= now.UtcDateTime) throw Fault.Login();
        auth.SetRequestTenant(tenant.Id);
        db.SelectTenant(tenant);
        return (tenant, user);
    }

    private static string Key(string stage, string token) =>
        $"signin:{stage}:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private IDataProtector Protector(string key)
    {
        var ctx = http.HttpContext ?? throw Fault.Login();
        var client = JsonSerializer.Serialize(new[] { ctx.Request.Host.ToString().ToLowerInvariant(),
            ctx.Connection.RemoteIpAddress?.ToString(), ctx.Request.Headers.UserAgent.ToString() });
        return protection.CreateProtector("LuXiu.SignIn.v1", key, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(client))));
    }
}
