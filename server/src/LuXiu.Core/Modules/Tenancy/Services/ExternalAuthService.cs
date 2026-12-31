using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace LuXiu.Core;

/// <summary>外部身份、一次性授权状态和本人绑定。</summary>
public sealed class ExternalAuthService(Database db, Access access, AuthService auth, SignInService signIn,
    ISessions sessions, ILdapAuthenticator ldap, IOAuthProviderClient oauth, OidcService oidc, IDistributedLock locks, RequestLimits limits, RuntimeSettingService settings)
{
    private sealed record Pending(long TenantId, long ProviderId, int Version, string Verifier, string Nonce, long? UserId, string? Sid);
    private static string RandomToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    private static string StateKey(long tenantId, string state) => $"{tenantId}:oauth:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));

    internal IWorkspace Resolve(string host, string? code, long? expected = null)
    {
        var match = db.BoundTenant(host);
        var tenant = !string.IsNullOrWhiteSpace(code)
            ? db.Main.Rows<Tenant>().First(t => t.Code == code) ?? throw Fault.Missing()
            : match ?? db.Workspace(expected ?? Store.System);
        if (match != null && match.Id != tenant.Id || expected.HasValue && expected != tenant.Id)
            throw new Fault(ErrorCodes.TenantHostMismatch);
        auth.SetRequestTenant(tenant.Id);
        db.SelectTenant(tenant);
        CheckTenant(tenant);
        return tenant;
    }

    private static AuthProvider Provider(Store store, long id, bool directory)
    {
        var row = store.Rows<AuthProvider>().First(p => p.Id == id && p.Enabled);
        if (row == null || (row.ProviderType == "LDAP") != directory) throw new Fault(ErrorCodes.ProviderUnavailable);
        return row;
    }

    internal ProviderOptions Available(IWorkspace tenant)
    {
        var store = db.For(tenant);
        var available = store.Rows<AuthProvider>().Where(x => x.Enabled).OrderBy(x => x.SortNo).OrderBy(x => x.Id)
            .ToList().Select(x => new ProviderChoice(x.Id, x.Code, x.Name, x.ProviderType, x.Icon)).ToArray();
        return new(available);
    }

    internal async Task<SignInResult> DirectoryLogin(IWorkspace tenant, LdapLoginInput input, CancellationToken ct)
    {
        var (provider, profile) = await DirectoryIdentity(tenant, input, ct);
        return SignIn(db.Workspace(tenant.Id), provider, profile);
    }

    internal async Task<UserIdentity> BindDirectory(LdapLoginInput input, CancellationToken ct)
    {
        var tenant = access.Tenant;
        if (input.TenantCode != null && input.TenantCode != tenant.Code) throw Fault.Denied();
        var (provider, profile) = await DirectoryIdentity(tenant, input, ct);
        var store = access.Current;
        using var lease = Lock(store, provider);
        return Bind(store, provider, profile, access.User.Id);
    }

    private async Task<(AuthProvider, ExternalProfile)> DirectoryIdentity(IWorkspace tenant, LdapLoginInput input, CancellationToken ct)
    {
        var provider = Provider(db.For(tenant), input.ProviderId, true);
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length > 1024) throw new Fault(ErrorCodes.LoginFailed);
        var account = Required(input.Account, 128);
        ExternalProfile? profile;
        try
        {
            profile = await ldap.AuthenticateAsync(ProviderConfig.Parse("LDAP", provider.ConfigJson),
                provider.HasSecret ? db.Unprotect(provider.SecretCipher) : "", account, input.Password, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { throw new Fault(ErrorCodes.ExternalAuthFailed); }
        if (profile == null) throw new Fault(ErrorCodes.LoginFailed);
        return (provider, profile);
    }

    private async Task<AuthorizationLink> Start(IWorkspace tenant, long providerId, string? sid, CancellationToken ct)
    {
        var provider = Provider(db.For(tenant), providerId, false);
        var nonce = RandomNumberGenerator.GetBytes(32);
        // 回调尚未登录，使用前八字节定位缓存分区，身份仍以受保护且一次性消费的记录为准。
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(nonce, tenant.Id);
        var state = WebEncoders.Base64UrlEncode(nonce);
        var config = ProviderConfig.Parse(provider.ProviderType, provider.ConfigJson);
        var verifier = provider.ProviderType == "OIDC" ? RandomToken() : "";
        var expected = provider.ProviderType == "OIDC" ? OidcService.Nonce() : "";
        var link = provider.ProviderType == "OIDC"
            ? await oidc.Authorize(config, state, verifier, expected, ct)
            : oauth.Authorize(provider.ProviderType, config, state);
        var pending = new Pending(tenant.Id, providerId, provider.Version, verifier, expected, sid == null ? null : access.User.Id, sid);
        sessions.SaveChallenge(StateKey(tenant.Id, state), db.Protect(JsonSerializer.Serialize(pending)), TimeSpan.FromMinutes(5));
        return new(link, state);
    }

    internal async Task<CallbackResult> Finish(string host, long providerId, CallbackInput input,
        System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct)
    {
        if (input.State is not { Length: 43 } || !Regex.IsMatch(input.State, @"\A[A-Za-z0-9_-]+\z"))
            throw new Fault(ErrorCodes.OAuthStateInvalid);
        var tenantId = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(WebEncoders.Base64UrlDecode(input.State));
        if (sessions.TakeChallenge(StateKey(tenantId, input.State)) is not { } raw)
            throw new Fault(ErrorCodes.OAuthStateInvalid);
        var pending = JsonSerializer.Deserialize<Pending>(db.Unprotect(raw))!;
        if (pending.TenantId != tenantId || pending.ProviderId != providerId) throw new Fault(ErrorCodes.OAuthStateInvalid);
        var tenant = Resolve(host, null, pending.TenantId);
        if (pending.UserId.HasValue)
        {
            auth.Authenticate(principal);
            if (access.User.Id != pending.UserId || access.User.TenantId != tenant.Id || access.Tenant.Id != tenant.Id ||
                principal.FindFirst("sid")?.Value != pending.Sid || access.User.MustChangePassword || access.Origin.MustChangePassword)
                throw Fault.Denied();
        }
        var store = db.For(tenant);
        var provider = Provider(store, providerId, false);
        if (provider.Version != pending.Version) throw new Fault(ErrorCodes.OAuthStateInvalid);
        var code = Required(input.Code, 4096);
        ExternalProfile profile;
        try
        {
            var config = ProviderConfig.Parse(provider.ProviderType, provider.ConfigJson);
            var secret = db.Unprotect(provider.SecretCipher);
            profile = provider.ProviderType == "OIDC"
                ? await oidc.Exchange(config, secret, code, pending.Verifier, pending.Nonce, ct)
                : await oauth.ExchangeAsync(provider.ProviderType, config, secret, code, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { throw new Fault(ErrorCodes.ExternalAuthFailed); }
        CheckTenant(db.Workspace(tenant.Id));
        if (pending.UserId.HasValue)
        {
            using var lease = Lock(store, provider);
            return new(true, store.Atomic(() => Bind(store, provider, profile, pending.UserId.Value)));
        }
        var result = SignIn(tenant, provider, profile);
        return new(false, null, result.AccessToken, result.RefreshToken, result.ExpiresIn, result.RefreshExpiresIn, result.User,
            result.RequiresTwoFactor, result.TwoFactorToken);
    }

    private ILockLease Lock(Store store, AuthProvider provider)
    {
        var lease = locks.TryAcquire($"provider:{store.TenantId}:{provider.Id}") ?? throw Fault.Conflict();
        if (store.Rows<AuthProvider>().Any(p => p.Id == provider.Id && p.Enabled && p.Version == provider.Version)) return lease;
        lease.Dispose();
        throw new Fault(ErrorCodes.ProviderUnavailable);
    }

    private static UserIdentity Bind(Store store, AuthProvider provider, ExternalProfile profile, long uid)
    {
        var external = Required(profile.ExternalId, 128);
        if (store.Rows<UserIdentity>().Any(x => x.ProviderId == provider.Id && (x.UserId == uid || x.ExternalId == external)))
            throw new Fault(ErrorCodes.ExternalBound);
        return store.Add(new UserIdentity { ProviderId = provider.Id, ProviderType = provider.ProviderType, UserId = uid,
            ExternalId = external, ExternalAccount = Optional(profile.Account, 128),
            ExternalName = Optional(UserIdentity.NameForDisplay(external, profile.Name), 128, nameof(profile.Name)),
            BoundAt = DateTime.UtcNow });
    }

    private SignInResult SignIn(IWorkspace tenant, AuthProvider provider, ExternalProfile profile)
    {
        CheckTenant(tenant);
        var store = db.For(tenant);
        using var lease = Lock(store, provider);
        var id = Required(profile.ExternalId, 128);
        var existing = store.Rows<UserIdentity>().First(x => x.ProviderId == provider.Id && x.ExternalId == id);
        if (existing == null || existing.ExternalId != id) throw new Fault(ErrorCodes.ExternalUnbound);
        var user = store.Get<User>(existing.UserId);
        if (user.Status != 1) throw new Fault(ErrorCodes.LoginFailed);
        var now = DateTime.UtcNow;
        var retry = LoginPolicy.RetryAfter(user, now);
        if (retry > 0) throw new Fault(ErrorCodes.AccountLocked, ("retryAfter", retry));
        if (user.WaitUntil > now) throw new Fault(ErrorCodes.LoginWait, ("retryAfter", (long)Math.Ceiling((user.WaitUntil.Value - now).TotalSeconds)));
        if (user.MustChangePassword && user.TemporaryUntil <= now) throw new Fault(ErrorCodes.TemporaryExpired);
        if (user.FailedLoginCount > 0 || user.LockedUntil != null) AccountLockService.Reset(store, user.Id);
        return signIn.Continue(tenant, user);
    }

    private void RequireOwnAccount()
    {
        if (access.User.TenantId != access.Tenant.Id) throw Fault.Denied();
    }

    internal ProviderOptions Options(string host, string? code) => Available(Resolve(host, code));

    internal async Task<SignInResult> LoginDirectory(string host, string? address, LdapLoginInput input, CancellationToken ct)
    {
        var tenant = Resolve(host, input.TenantCode);
        await limits.Issue(settings, "ldap:" + address, ct);
        return await DirectoryLogin(tenant, input, ct);
    }

    internal async Task<AuthorizationLink> Authorize(string host, string? address, long providerId, AuthorizeInput? input, System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct)
    {
        if (input?.Bind != true)
        {
            var target = Resolve(host, input?.TenantCode);
            await limits.Issue(settings, "authorize:" + address, ct);
            return await Start(target, providerId, null, ct);
        }
        auth.Authenticate(principal);
        RequireOwnAccount();
        if (access.User.MustChangePassword || access.Origin.MustChangePassword) throw new Fault(ErrorCodes.PasswordChangeRequired);
        var tenant = Resolve(host, input.TenantCode, access.Tenant.Id);
        await limits.Issue(settings, "authorize:" + address, ct);
        return await Start(tenant, providerId, principal.FindFirst("sid")?.Value ?? throw Fault.Login(), ct);
    }

    internal async Task<UserIdentity> BindDirectory(string? address, LdapLoginInput input, CancellationToken ct)
    {
        RequireOwnAccount();
        await limits.Issue(settings, "ldap:" + address, ct);
        return await BindDirectory(input, ct);
    }

    internal List<UserIdentity> Bindings()
    {
        RequireOwnAccount();
        var uid = access.User.Id;
        var bindings = access.Current.Rows<UserIdentity>().Where(x => x.UserId == uid).ToList();
        foreach (var item in bindings)
            item.ExternalName = UserIdentity.NameForDisplay(item.ExternalId, item.ExternalName) ?? "";
        return bindings;
    }

    internal bool Unbind(long id)
    {
        RequireOwnAccount();
        var tenant = access.Tenant.Id;
        var uid = access.User.Id;
        if (access.Current.Db.Deleteable<UserIdentity>().Where(x => x.Id == id && x.TenantId == tenant && x.UserId == uid)
            .ExecuteCommand() != 1) throw Fault.Missing();
        return true;
    }
}
