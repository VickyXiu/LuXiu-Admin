namespace LuXiu.Core;

/// <summary>认证源维护。</summary>
public sealed class AuthProviders(Database db, Access access, IDistributedLock locks)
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
                old.ClientId != config.ClientId || old.CorpId != config.CorpId)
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
}
