using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;

namespace LuXiu.Core;

/// <summary>目录服务的探活及身份校验。</summary>
public interface ILdapAuthenticator
{
    /// <summary>验证目录绑定及搜索根。</summary>
    Task<bool> TestAsync(ProviderConfig config, string secret, CancellationToken ct);
    /// <summary>按不可变目录标识返回已验证的用户。</summary>
    Task<ExternalProfile?> AuthenticateAsync(ProviderConfig config, string secret, string account, string password, CancellationToken ct);
}

/// <summary>只连接部署方明确批准的目录，强制加密并禁用引用追踪。</summary>
public sealed class LdapAuthenticator(IConfiguration cfg) : ILdapAuthenticator
{
    private LdapConnection Open(ProviderConfig config, string dn, string password)
    {
        var allowed = cfg["Authentication:AllowedLdapServers"]?.Split(',', StringSplitOptions.TrimEntries);
        if (allowed?.Contains($"{config.Host}:{config.DirectoryPort}", StringComparer.OrdinalIgnoreCase) != true)
            throw ProviderConfig.Invalid();
        var connection = new LdapConnection(new LdapDirectoryIdentifier(config.Host, config.DirectoryPort))
        {
            AuthType = dn.Length == 0 ? AuthType.Anonymous : AuthType.Basic, Timeout = TimeSpan.FromSeconds(8)
        };
        try
        {
            connection.SessionOptions.ProtocolVersion = 3;
            connection.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
            if (config.UseSsl) connection.SessionOptions.SecureSocketLayer = true;
            else connection.SessionOptions.StartTransportLayerSecurity(null);
            if (dn.Length == 0) connection.Bind();
            else connection.Bind(new NetworkCredential(dn, password));
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    /// <inheritdoc/>
    public Task<bool> TestAsync(ProviderConfig config, string secret, CancellationToken ct) => Task.Run(() =>
    {
        using var connection = Open(config, config.BindDn, secret);
        var request = new SearchRequest(config.BaseDn, "(objectClass=*)", SearchScope.Base, "1.1");
        return ((SearchResponse)connection.SendRequest(request)).Entries.Count == 1;
    }, ct);

    /// <inheritdoc/>
    public Task<ExternalProfile?> AuthenticateAsync(ProviderConfig config, string secret, string account, string password,
        CancellationToken ct) => Task.Run<ExternalProfile?>(() =>
    {
        if (string.IsNullOrWhiteSpace(password) || password.Contains('\0')) return null;
        using var connection = Open(config, config.BindDn, secret);
        var escaped = string.Concat(Encoding.UTF8.GetBytes(account).Select(b => $"\\{b:X2}"));
        var filter = config.UserFilter.Replace("{account}", escaped).Replace("{0}", escaped);
        var request = new SearchRequest(config.BaseDn, filter, SearchScope.Subtree,
            config.AccountAttr, config.NameAttr, config.EmailAttr, "entryUUID", "objectGUID") { SizeLimit = 2 };
        var result = (SearchResponse)connection.SendRequest(request);
        if (result.Entries.Count != 1) return null;
        var entry = result.Entries[0];
        string? Text(string key) => entry.Attributes[key]?.GetValues(typeof(string)).FirstOrDefault() as string;
        var id = entry.Attributes["objectGUID"]?[0] is byte[] bytes ? new Guid(bytes).ToString() : Text("entryUUID");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(entry.DistinguishedName)) return null;
        var login = Text(config.AccountAttr);
        if (string.IsNullOrEmpty(login) || !string.Equals(login, account, StringComparison.OrdinalIgnoreCase)) return null;
        ct.ThrowIfCancellationRequested();
        try
        {
            using var verified = Open(config, entry.DistinguishedName, password);
            return new ExternalProfile(id, login, Text(config.NameAttr) ?? login, Text(config.EmailAttr));
        }
        catch (LdapException error) when (error.ErrorCode == 49) { return null; }
    }, ct);
}
