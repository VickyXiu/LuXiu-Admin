using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace LuXiu.Core;

/// <summary>开放应用签名认证和租户绑定。</summary>
public sealed class SignatureAuthService(Database db, Access access, IDataProtectionProvider keys, ISessions sessions, RequestLimits limits, TimeProvider clock)
{
    /// <summary>已定位的应用，仅用于记录调用结果。</summary>
    public OpenApiApp? Application { get; private set; }
    /// <summary>应用归属的租户存储。</summary>
    public Store? Store { get; private set; }

    /// <summary>参与本次验签的密钥标识。</summary>
    public long? KeyId { get; private set; }
    /// <summary>匹配的端点策略。</summary>
    public EndpointPolicy? Policy { get; private set; }
    /// <summary>已匹配的目录信息。</summary>
    public OpenEndpoint Endpoint { get; private set; } = null!;
    private IWorkspace Resolve(string key)
    {
        if (key.Length == 48 && key.All(Uri.IsHexDigit) &&
            long.TryParse(key[..16], System.Globalization.NumberStyles.HexNumber, null, out var tenantId))
            return tenantId == LuXiu.Core.Store.System ? db.Workspace(tenantId) :
                TenantService.Find(db.Main, tenantId) ?? throw new Fault(ErrorCodes.OpenInvalid);
        throw new Fault(ErrorCodes.OpenInvalid);
    }

    /// <summary>核对签名和应用状态，消费随机串后校验端点授权。</summary>
    public async Task VerifyAsync(string key, string method, string target, string timestamp, string nonce,
        byte[] bodyHash, string signature, string required, string? keyId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        SignatureRules.Validate(timestamp, nonce, now.ToUnixTimeSeconds());
        var tenant = Resolve(key);
        CheckTenant(tenant);
        Store = db.For(tenant);
        Application = Store.Rows<OpenApiApp>().First(x => x.AppKey == key) ?? throw new Fault(ErrorCodes.OpenInvalid);
        var app = Application;
        if (!string.Equals(app.AppKey, key, StringComparison.Ordinal)) throw new Fault(ErrorCodes.OpenInvalid);
        KeyId = app.DefaultKeyId;
        if (!string.IsNullOrEmpty(keyId))
        {
            if (!long.TryParse(keyId, out var selected)) throw new Fault(ErrorCodes.OpenInvalid);
            if (selected <= 0) throw new Fault(ErrorCodes.OpenInvalid);
            KeyId = selected;
        }
        var encrypted = app.EncryptedSecret;
        if (KeyId is long selectedId)
        {
            var record = Store.Rows<ApplicationKey>().First(k => k.Id == selectedId && k.AppId == app.Id);
            if (record == null || record.RevokedAt != null || record.ExpiresAt <= now.UtcDateTime)
                throw new Fault(ErrorCodes.OpenInvalid);
            encrypted = record.Cipher;
        }
        if (string.IsNullOrEmpty(encrypted)) throw new Fault(ErrorCodes.OpenRotate);
        string secret;
        try { secret = keys.CreateProtector("LuXiu.OpenApp.v1", app.AppKey).Unprotect(encrypted); }
        catch (CryptographicException) { throw new Fault(ErrorCodes.OpenInvalid); }
        if (!SignatureRules.Matches(secret, method, target, timestamp, nonce, bodyHash, signature))
            throw new Fault(ErrorCodes.OpenInvalid);
        if (app.Status != 1 || app.ExpireTime <= now.UtcDateTime) throw new Fault(ErrorCodes.OpenInactive);
        // 防重放与流量配额分离，已验签的随机串即使被限流，也不能再次使用。
        if (!sessions.TryUse($"{tenant.Id}:open:{key}:{nonce}", TimeSpan.FromMinutes(10)))
            throw new Fault(ErrorCodes.OpenReplay);
        await limits.Signed(tenant.Id, key, app.RateLimitPerMin, ct);
        if (!app.AllowedScopes.Contains(required, StringComparer.Ordinal)) throw new Fault(ErrorCodes.OpenScope);
        Endpoint = OpenCatalogSeed.All.Single(e => e.Code == required);
        if ((tenant.Id == LuXiu.Core.Store.System) != (Endpoint.Realm == "SYSTEM")) throw new Fault(ErrorCodes.OpenScope);
        db.SelectTenant(tenant);
        Policy = db.Context.Effective<EndpointPolicy>(p => p.Code == required).SingleOrDefault();
        if (Policy?.Enabled != true) throw new Fault(ErrorCodes.OpenDisabled);
        if (Policy.Maintenance) throw new Fault(ErrorCodes.OpenMaintenance);
        if (Policy.RateLimitPerMin is int cap) await limits.Signed(tenant.Id, key + ":" + required, cap, ct);
        access.LoadApplication(tenant, app, Endpoint);
    }
}
