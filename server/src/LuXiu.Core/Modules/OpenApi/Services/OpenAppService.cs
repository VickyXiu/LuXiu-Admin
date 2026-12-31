using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

/// <summary>开放应用和调用记录。</summary>
public sealed class OpenAppService(Database db, Access access, UserService users, IDataProtectionProvider keys, OpenPolicyService governance, TimeProvider clock)
{
    private Store Store => access.Current;
    /// <summary>开放端点目录。</summary>
    public IReadOnlyList<OpenEndpoint> Endpoints(bool english, bool allRealms)
    {
        if (allRealms && !access.IsSystem) throw Fault.Denied();
        var policies = governance.Policies().ToDictionary(p => p.Code);
        return OpenCatalogSeed.All.Where(e => allRealms || (e.Realm == "SYSTEM") == access.IsSystem)
            .Select(e => e with { Description = english ? e.English : e.Description,
                Policy = policies.GetValueOrDefault(e.Code) }).ToArray();
    }

    /// <summary>查询开放应用。</summary>
    public Page<OpenApiApp> List(Query q) => q.Read(Store.Rows<OpenApiApp>()
        .WhereIF(q.Text != "", x => x.Name.Contains(q.Text) || x.AppKey.Contains(q.Text))
        .WhereIF(q.Status.HasValue, x => x.Status == q.Status));

    /// <summary>分页查询调用记录。</summary>
    private IEnumerable<OpenApiCallLog> History(long? id = null, string? trace = null)
    {
        var tenant = Store.TenantId;
        foreach (var row in Store.Rows<LogArchive>().Where(x => x.LogType == "OPEN_API" && x.TenantId == tenant)
            .WhereIF(id.HasValue, x => x.Id == id).WhereIF(!string.IsNullOrWhiteSpace(trace), x => x.TraceId == trace).ToList())
        {
            var call = AuditService.Read<OpenApiCallLog>(row);
            call.Source = "ARCHIVE";
            yield return call;
        }
    }

    /// <summary>仅返回当前应用所属租户的实时或归档调用，统一遮罩来源。</summary>
    public Page<OpenApiCallLog> Calls(Query q, string? appKey, int? statusCode, string? scope, string? traceId,
        bool? reused, string? source, bool batches = false)
    {
        if (source is not (null or "" or "LIVE" or "ALL" or "ARCHIVE")) throw new Fault(ErrorCodes.AuditFilterInvalid);
        q.SortOrder ??= "desc";
        var live = Store.Rows<OpenApiCallLog>().WhereIF(!string.IsNullOrWhiteSpace(appKey), x => x.AppKey == appKey)
            .WhereIF(statusCode.HasValue, x => x.StatusCode == statusCode)
            .WhereIF(!string.IsNullOrWhiteSpace(scope), x => x.Scope == scope)
            .WhereIF(!string.IsNullOrWhiteSpace(traceId), x => x.TraceId == traceId)
            .WhereIF(reused.HasValue, x => x.Reused == reused)
            .WhereIF(batches, x => x.BatchCount > 0)
            .WhereIF(q.Text != "", x => x.AppKey.Contains(q.Text) || x.Endpoint.Contains(q.Text) || x.TraceId.Contains(q.Text));
        Page<OpenApiCallLog> page;
        if (source is "ARCHIVE" or "ALL")
        {
            var rows = History(trace: traceId).Where(x => (string.IsNullOrWhiteSpace(appKey) || x.AppKey == appKey) &&
                (string.IsNullOrWhiteSpace(scope) || x.Scope == scope) && (statusCode == null || x.StatusCode == statusCode) &&
                (reused == null || x.Reused == reused) && (!batches || x.BatchCount > 0) &&
                new[] { x.AppKey, x.Endpoint, x.TraceId }.Any(v => v.Contains(q.Text, StringComparison.OrdinalIgnoreCase)));
            if (source == "ALL") rows = live.ToList().Concat(rows).DistinctBy(x => x.Id);
            page = q.Memory(rows, "calledAt");
        }
        else page = q.Read(live, "calledAt");
        foreach (var call in page.Items) call.Ip = AuditService.MaskIp(call.Ip);
        return page;
    }

    /// <summary>根据调用编号读取已脱敏的追踪摘要。</summary>
    public OpenApiCallLog Detail(long id)
    {
        var item = Store.Rows<OpenApiCallLog>().First(c => c.Id == id) ?? History(id).FirstOrDefault() ?? throw Fault.Missing();
        item.Ip = AuditService.MaskIp(item.Ip);
        return item;
    }

    /// <summary>按相同请求编号查询原始调用、重试与结果复用。</summary>
    public Page<OpenApiCallLog> Attempts(long id, Query q)
    {
        var row = Detail(id);
        if (!row.RequestId.HasValue) return q.Slice(new[] { row });
        var rows = Store.Rows<OpenApiCallLog>().Where(c => c.RequestId == row.RequestId && c.AppId == row.AppId).ToList()
            .Concat(History().Where(c => c.RequestId == row.RequestId && c.AppId == row.AppId)).DistinctBy(c => c.Id);
        var page = q.Memory(rows, "calledAt");
        foreach (var call in page.Items) call.Ip = AuditService.MaskIp(call.Ip);
        return page;
    }

    /// <summary>批次内逐项结果，整批事务失败时所有行标为失败。</summary>
    public Page<OpenCallItem> Items(long id, Query q, bool english)
    {
        Detail(id);
        var page = q.Read(Store.Rows<OpenCallItem>().Where(c => c.CallId == id), "itemNo");
        // ApiGuard 仅为用户批处理登记逐项结果，查看调用日志不授予用户目录权限。
        foreach (var item in page.Items) item.ResourceType = english ? "User" : "用户";
        var ids = page.Items.Select(i => i.ResourceId).Distinct().ToArray();
        if (ids.Length == 0 || !access.Permissions.Contains("user.view")) return page;
        var names = users.Visible().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.RealName })
            .ToList().ToDictionary(u => u.Id, u => u.RealName);
        foreach (var item in page.Items) item.ResourceName = names.GetValueOrDefault(item.ResourceId);
        return page;
    }

    private (ApplicationKey Key, string Secret) Issue(OpenApiApp app, bool primary, DateTime? expires)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var limit = now.AddDays(governance.Defaults().KeyLifetimeDays);
        if (expires <= now || expires > limit) throw new Fault(ErrorCodes.OpenPolicyInvalid);
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var cipher = keys.CreateProtector("LuXiu.OpenApp.v1", app.AppKey).Protect(secret);
        var key = Store.Add(new ApplicationKey { AppId = app.Id, Cipher = cipher, IsPrimary = primary, ExpiresAt = expires ?? limit });
        if (primary)
        {
            app.DefaultKeyId = key.Id;
            app.AppSecret = secret;
            app.EncryptedSecret = cipher;
            app.AppSecretHash = "";
        }
        return (key, secret);
    }

    /// <summary>查询当前应用的密钥元数据。</summary>
    public List<ApplicationKey> Keys(long id)
    {
        Store.Get<OpenApiApp>(id);
        return Store.Rows<ApplicationKey>().Where(k => k.AppId == id).OrderByDescending(k => k.Id).ToList();
    }

    /// <summary>签发并行密钥，不改变缺省签名密钥。</summary>
    public IssuedKey AddKey(long id, IssueKey input)
    {
        var row = Store.Get<OpenApiApp>(id);
        var (key, secret) = Issue(row, false, input.ExpiresAt?.UtcDateTime);
        return new(key, secret);
    }

    /// <summary>仅吊销指明的应用密钥。</summary>
    public ApplicationKey Revoke(long id, long keyId) => Store.Atomic(() =>
    {
        var app = Store.Get<OpenApiApp>(id);
        var key = Store.Rows<ApplicationKey>().First(k => k.AppId == id && k.Id == keyId) ?? throw Fault.Missing();
        if (key.RevokedAt != null) return key;
        key.RevokedAt = clock.GetUtcNow().UtcDateTime;
        key.Cipher = "";
        if (key.Id == app.DefaultKeyId)
        {
            app.EncryptedSecret = null;
            Store.Save(app, app.Version);
        }
        return Store.Save(key, key.Version);
    });

    /// <summary>轮换默认密钥，允许旧密钥在宽限期内按标识继续使用。</summary>
    public OpenApiApp Rotate(long id, int graceMinutes) => Store.Atomic(() =>
    {
        if (graceMinutes is < 0 or > 10080) throw new Fault(ErrorCodes.OpenPolicyInvalid);
        var app = Store.Get<OpenApiApp>(id);
        var now = clock.GetUtcNow().UtcDateTime;
        if (app.DefaultKeyId is long oldId)
        {
            var old = Store.Get<ApplicationKey>(oldId);
            old.IsPrimary = false;
            if (old.ExpiresAt > now.AddMinutes(graceMinutes)) old.ExpiresAt = now.AddMinutes(graceMinutes);
            if (graceMinutes == 0) { old.RevokedAt ??= now; old.Cipher = ""; }
            Store.Save(old, old.Version);
        }
        else if (!string.IsNullOrEmpty(app.EncryptedSecret) && graceMinutes > 0)
        {
            // 早期单密钥应用在首次平滑轮换时保留旧密钥的独立编号。
            Store.Add(new ApplicationKey { AppId = app.Id, Cipher = app.EncryptedSecret, ExpiresAt = now.AddMinutes(graceMinutes) });
        }
        Issue(app, true, null);
        return Store.Save(app, app.Version);
    });

    /// <summary>维护本域应用及授权，未传部门范围时保留仍生效的限制。</summary>
    public OpenApiApp Save(long? id, AppInput input) => Store.Atomic(() =>
    {
        var row = id.HasValue ? Store.Get<OpenApiApp>(id.Value) : new OpenApiApp { Id = Yitter.IdGenerator.YitIdHelper.NextId() };
        row.Name = Required(input.Name, 100);
        row.Status = Status(input.Status);
        row.ExpireTime = input.ExpireTime;
        row.RateLimitPerMin = Present(input.RateLimitPerMin);
        if (row.RateLimitPerMin < 1) throw new Fault(ErrorCodes.OpenApiLimitInvalid);
        var scopes = (input.AllowedScopes ?? throw new Fault(ErrorCodes.FieldRequired, ("field", "allowedScopes"))).Distinct().ToArray();
        var allowed = OpenCatalogSeed.All.Where(e => (e.Realm == "SYSTEM") == access.IsSystem).ToDictionary(e => e.Code);
        if (scopes.Except(allowed.Keys).Any()) throw new Fault(ErrorCodes.OpenApiScopeInvalid);
        var grants = input.Grants ?? row.Grants.Where(g => scopes.Contains(g.Code)).ToArray();
        if (grants.Any(g => g == null || !scopes.Contains(g.Code) || !(
            g.OrgIds is { Length: > 0 and <= 500 } && g.TenantIds == null && OpenCatalogSeed.SupportsDepartments(allowed[g.Code]) ||
            g.TenantIds is { Length: > 0 and <= 500 } && g.OrgIds == null && OpenCatalogSeed.SupportsTenants(allowed[g.Code]))) || grants.Select(g => g.Code).Distinct().Count() != grants.Length)
            throw new Fault(ErrorCodes.OpenApiScopeInvalid);
        var tenants = grants.SelectMany(g => g.TenantIds ?? []).Distinct().ToArray();
        if (!TenantService.AllExist(db.Main, tenants))
            throw new Fault(ErrorCodes.OpenApiScopeInvalid);
        var ids = grants.SelectMany(g => g.OrgIds ?? []).Distinct().ToArray();
        if (!OrganizationService.AllEnabled(Store, ids))
            throw new Fault(ErrorCodes.OpenApiScopeInvalid);
        row.AllowedScopesJson = JsonSerializer.Serialize(scopes);
        row.GrantsJson = JsonSerializer.Serialize(grants);
        if (id.HasValue) return Store.Save(row, input.Version);
        row.AppKey = $"{Store.TenantId:x16}{Guid.NewGuid():N}";
        Issue(row, true, null);
        return Store.Add(row);
    });

    internal OpenApiApp App(long id) => Store.Get<OpenApiApp>(id);

    internal bool Delete(long id)
    {
        Store.Remove(App(id));
        return true;
    }
}
