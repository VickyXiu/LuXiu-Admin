namespace LuXiu.Core;

/// <summary>认证源维护。</summary>
public sealed class AuthProviderService(Database db, Access access, IDistributedLock locks, ILdapAuthenticator ldap, OidcService oidc)
{
    private Store Store => access.Current;
    internal void Require(bool write)
    {
        if (write || !access.Permissions.Contains("settings.view")) access.Require("settings.manage");
    }

    internal AuthProvider Save(long? id, ProviderInput input)
    {
        using var lease = id.HasValue ? locks.TryAcquire($"provider:{Store.TenantId}:{id}") ?? throw Fault.Conflict() : null;
        var row = id.HasValue ? Store.Get<AuthProvider>(id.Value) : new AuthProvider();
        if (id.HasValue && input.Version != row.Version) throw Fault.Conflict();
        var code = Key(input.Code);
        if (Store.Rows<AuthProvider>().Any(p => p.Id != row.Id && p.Code == code)) throw Fault.Duplicate();
        var json = Required(input.ConfigJson, 4000);
        var config = ProviderConfig.Parse(input.ProviderType, json);
        var keep = string.IsNullOrWhiteSpace(input.Secret) || input.Secret == "******";
        if (id.HasValue && (row.ProviderType != input.ProviderType || row.ConfigJson != json))
        {
            var old = ProviderConfig.Parse(row.ProviderType, row.ConfigJson);
            if (row.ProviderType != input.ProviderType || old.Host != config.Host || old.DirectoryPort != config.DirectoryPort ||
                old.BindDn != config.BindDn || old.BaseDn != config.BaseDn || old.TokenUrl != config.TokenUrl ||
                old.UserInfoUrl != config.UserInfoUrl || old.AuthorizeUrl != config.AuthorizeUrl ||
                old.ClientId != config.ClientId || old.CorpId != config.CorpId || old.Issuer != config.Issuer ||
                old.MetadataAddress != config.MetadataAddress || old.JwksUri != config.JwksUri ||
                !old.SamePublicKeys(config) || old.RedirectUri != config.RedirectUri)
            {
                if (Store.Rows<UserIdentity>().Any(x => x.ProviderId == row.Id)) throw new Fault(ErrorCodes.ProviderInUse);
                if (keep && row.HasSecret) throw ProviderConfig.Invalid();
            }
        }
        if (!keep)
        {
            if (input.Secret!.Length > 300) throw ProviderConfig.Invalid();
            row.SecretCipher = db.Protect(input.Secret);
            if (row.SecretCipher.Length > 1024) throw ProviderConfig.Invalid();
        }
        if (!row.HasSecret && (input.ProviderType != "LDAP" || config.BindDn.Length > 0)) throw ProviderConfig.Invalid();
        row.ProviderType = input.ProviderType;
        row.ConfigJson = json;
        row.Code = code;
        row.Name = Required(input.Name, 100);
        row.Icon = Optional(input.Icon, 64);
        row.Enabled = Present(input.Enabled);
        row.SortNo = Present(input.SortNo);
        row.Remark = Optional(input.Remark, 255);
        return id.HasValue ? Store.Save(row, input.Version) : Store.Add(row);
    }

    internal void Remove(long id, int version)
    {
        using var lease = locks.TryAcquire($"provider:{Store.TenantId}:{id}") ?? throw Fault.Conflict();
        var row = Store.Get<AuthProvider>(id);
        if (version != row.Version) throw Fault.Conflict();
        if (Store.Rows<UserIdentity>().Any(x => x.ProviderId == id)) throw new Fault(ErrorCodes.ProviderInUse);
        row.Code = "deleted-" + id;
        row.SecretCipher = "";
        Store.Remove(row);
    }

    internal List<AuthProvider> List() => Store.Rows<AuthProvider>().OrderBy(p => p.SortNo).OrderBy(p => p.Id).ToList();

    internal async Task<ProviderCheck> Check(long id, bool english, CancellationToken ct)
    {
        var row = Store.Get<AuthProvider>(id);
        bool ok;
        var directory = row.ProviderType == "LDAP";
        try
        {
            var config = ProviderConfig.Parse(row.ProviderType, row.ConfigJson);
            var secret = row.HasSecret ? db.Unprotect(row.SecretCipher) : "";
            ok = directory ? await ldap.TestAsync(config, secret, ct) : secret.Length > 0;
            if (ok && row.ProviderType == "OIDC") await oidc.Metadata(config, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { ok = false; }
        var message = !ok ? (english ? "Provider check failed." : "认证源检查失败。")
            : directory ? (english ? "Directory connection verified." : "目录连接成功。")
            : row.ProviderType == "OIDC" ? (english ? "Issuer and signing keys verified." : "颁发者与签名公钥核验通过。")
            : (english ? "Authorization settings are complete." : "授权配置完整。");
        return new ProviderCheck(ok, message);
    }
}
