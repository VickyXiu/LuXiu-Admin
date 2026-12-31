using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

internal record PlannedRow(ImportRow Row, long Id, int Version, long OrgId, long PosId);

internal record ImportPlan(string Kind, string Mode, List<PlannedRow> Rows);

/// <summary>待提交的组织导入预览缓存。</summary>
public sealed class ImportCacheService(ISessions sessions, IDataProtectionProvider protection, BusinessCache cache,
    TimeProvider clock)
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);
    private record Entry(string Data, DateTimeOffset Until);
    private string Key(Access access, string token)
    {
        var digest = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
        return cache.Key(access.Tenant.Id, $"org-import:{access.Origin.Id}:{access.User.Id}:{digest}");
    }

    internal string Save(Access access, ImportPlan plan)
    {
        var token = "imp_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var key = Key(access, token);
        var value = protection.CreateProtector(key).Protect(JsonSerializer.Serialize(plan));
        cache.SaveState(key, new Entry(value, clock.GetUtcNow() + Ttl), Ttl);
        return token;
    }

    internal ImportPlan Take(Access access, string token, Action<string> authorize, ImportCommit? input = null)
    {
        if (token.Length != 68 || !token.StartsWith("imp_", StringComparison.Ordinal))
            throw new Fault(ErrorCodes.ImportTokenInvalid);
        var key = Key(access, token);
        var entry = cache.State<Entry>(key);
        if (input == null && entry == null)
        {
            key += ":receipt";
            entry = cache.State<Entry>(key);
        }
        var value = entry?.Until > clock.GetUtcNow() ? entry.Data : null;
        if (value == null) throw new Fault(ErrorCodes.ImportTokenInvalid);
        var plan = JsonSerializer.Deserialize<ImportPlan>(protection.CreateProtector(key).Unprotect(value))!;
        authorize(plan.Kind);
        if (input == null) return plan;
        if (input.Mode is not ("CREATE_ONLY" or "UPSERT") || input.Mode != plan.Mode)
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "mode"));
        if (!Present(input.SkipErrors) && plan.Rows.FirstOrDefault(p => !p.Row.Valid)?.Row is { } error)
            throw new Fault(ErrorCodes.ImportHasErrors, ("rowNo", error.RowNo), ("reason", error.Reason));
        if (!sessions.TryUse(key, Ttl)) throw new Fault(ErrorCodes.ImportTokenInvalid);
        cache.DropState(key);
        // 提交权限一次性消费，独立回执只保留失败行，不能用于再次提交。
        key += ":receipt";
        var receipt = new ImportPlan(plan.Kind, plan.Mode, plan.Rows.Where(x => !x.Row.Valid).ToList());
        var data = protection.CreateProtector(key).Protect(JsonSerializer.Serialize(receipt));
        cache.SaveState(key, new Entry(data, clock.GetUtcNow() + Ttl), Ttl);
        return plan;
    }
}
