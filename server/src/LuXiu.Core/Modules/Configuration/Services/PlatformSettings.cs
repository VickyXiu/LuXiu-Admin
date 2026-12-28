using Microsoft.Extensions.Caching.Memory;
using System.Globalization;

namespace LuXiu.Core;

/// <summary>按请求或任务轮次读取平台内置策略。跨实例通过主库版本核对，缓存中只保存密文。</summary>
public sealed class PlatformSettings(Database db, IConfiguration cfg, SecretValues secrets, IMemoryCache cache)
{
    /// <summary>当前参数所属的租户。</summary>
    public long TenantId => db.Context.Owner;
    private sealed record Snapshot(long Revision, Dictionary<string, Parameter> Values);
    private Snapshot? snapshot;

    private Snapshot Load()
    {
        var main = db.Context;
        // 内置参数不可删除，补种和每次更新均使版本和递增。禁止把事务内未提交的值放入共享缓存。
        var committed = main.Db.Ado.Transaction == null;
        var rows = main.Rows<Parameter>().Where(p => p.BuiltIn);
        if (committed && cache.TryGetValue<Snapshot>((main.Owner, typeof(Snapshot)), out var hit) && hit != null &&
            rows.Sum(p => (long)p.Version + 1) == hit.Revision) return hit;
        var values = rows.ToList().ToDictionary(p => p.Code);
        var updated = new Snapshot(values.Values.Sum(p => (long)p.Version + 1), values);
        if (committed) cache.Set((main.Owner, typeof(Snapshot)), updated);
        return updated;
    }

    /// <summary>开启新的读取轮次，下一次访问会重新核对数据库修订号。</summary>
    public void Refresh() => snapshot = null;

    private long snapshotOwner;
    private Parameter? Row(string code)
    {
        if (snapshotOwner != db.Context.Owner) { snapshotOwner = db.Context.Owner; Refresh(); }
        return (snapshot ??= Load()).Values.GetValueOrDefault(code);
    }

    /// <summary>读取非敏感参数，缺项回退内置值。</summary>
    public string Text(string code)
    {
        var row = Row(code);
        if (row?.IsSecret == true || code is "captcha.secret" or "mail.password" or ParameterSeed.AmapKey) throw new Fault(ErrorCodes.ParameterProtected);
        var value = row?.DefaultValue ?? ParameterSeed.Initial(cfg, code);
        if (!ParameterSeed.Accepts(code, value)) throw new Fault(ErrorCodes.ParameterInvalid);
        return value;
    }

    /// <summary>读取已校验的整数。</summary>
    public int Number(string code) => int.Parse(Text(code), CultureInfo.InvariantCulture);

    /// <summary>仅在服务器实际发信或验证挑战时解密，不进入接口模型和缓存。</summary>
    public string Secret(string code)
    {
        if (code is not ("captcha.secret" or "mail.password")) throw new Fault(ErrorCodes.ParameterProtected);
        return Row(code) is { IsSecret: true, DefaultValue.Length: > 0 } row
            ? secrets.Reveal($"{TenantId}:parameter:{code}", row.DefaultValue) : "";
    }

    /// <summary>仅区划同步允许租户未设置密钥时使用平台密钥，密文按所属租户解密。</summary>
    public string AmapKey()
    {
        var owner = TenantId;
        var row = Row(ParameterSeed.AmapKey);
        if (owner != Store.Platform && string.IsNullOrEmpty(row?.DefaultValue))
        {
            owner = Store.Platform;
            row = db.Main.Rows<Parameter>().First(p => p.BuiltIn && p.Code == ParameterSeed.AmapKey);
        }
        if (row is not { IsSecret: true, DefaultValue.Length: > 0 }) throw new Fault(ErrorCodes.RegionAmapKeyMissing);
        return secrets.Reveal($"{owner}:parameter:{ParameterSeed.AmapKey}", row.DefaultValue);
    }

    /// <summary>当前调度时区。</summary>
    public TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(Text("log_archive.zone"));
}
