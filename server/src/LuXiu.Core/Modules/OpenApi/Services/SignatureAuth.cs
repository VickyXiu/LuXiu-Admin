using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace LuXiu.Core;

/// <summary>开放应用签名认证和租户绑定。</summary>
public sealed class SignatureAuth(Database db, Access access, IDataProtectionProvider keys, IRequestWindow window, TimeProvider clock)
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
    private Tenant Resolve(string key)
    {
        if (key.Length == 48 && key.All(Uri.IsHexDigit) &&
            long.TryParse(key[..16], System.Globalization.NumberStyles.HexNumber, null, out var tenantId))
            return db.Main.Rows<Tenant>().First(x => x.Id == tenantId) ?? throw new Fault(ErrorCodes.OpenInvalid);
        // 旧版应用标识没有租户前缀，轮换时保留应用标识。
        if (key.Length == 32 && key.All(Uri.IsHexDigit))
        {
            var shared = db.Main.Rows<OpenApiApp>().ClearFilter().First(x => !x.IsDeleted && x.AppKey == key);
            if (shared != null) return db.Main.Get<Tenant>(shared.TenantId);
            foreach (var tenant in db.Main.Rows<Tenant>().Where(t => t.TenantType == 2 && t.Status == 1).ToList())
                if (db.For(tenant).Rows<OpenApiApp>().Any(x => x.AppKey == key)) return tenant;
        }
        throw new Fault(ErrorCodes.OpenInvalid);
    }

    /// <summary>核对签名和应用状态，消费随机串后校验端点授权。</summary>
    public void Verify(string key, string method, string target, string timestamp, string nonce,
        byte[] bodyHash, string signature, string required, string? keyId = null)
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
        window.Accept(tenant.Id, key, nonce, app.RateLimitPerMin, now.ToUnixTimeMilliseconds());
        if (!app.AllowedScopes.Contains(required, StringComparer.Ordinal)) throw new Fault(ErrorCodes.OpenScope);
        Endpoint = OpenCatalog.All.Single(e => e.Code == required);
        if ((tenant.Id == LuXiu.Core.Store.Platform) != (Endpoint.Realm == "PLATFORM")) throw new Fault(ErrorCodes.OpenScope);
        db.SelectTenant(tenant);
        Policy = db.Context.Rows<EndpointPolicy>().First(p => p.Code == required);
        if (Policy?.Enabled != true) throw new Fault(ErrorCodes.OpenDisabled);
        if (Policy.Maintenance) throw new Fault(ErrorCodes.OpenMaintenance);
        if (Policy.RateLimitPerMin is int cap) window.Accept(tenant.Id, key + ":" + required, nonce, cap, now.ToUnixTimeMilliseconds());
        access.LoadApplication(tenant, app, Endpoint);
    }
}
