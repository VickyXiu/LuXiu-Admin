using System.Globalization;

namespace LuXiu.Core;

/// <summary>按当前域的全局基线及租户覆盖读取策略。跨实例通过主库版本核对，缓存中只保存密文。</summary>
public sealed class RuntimeSettingService(Database db, IConfiguration cfg, SecretValueService secrets, BusinessCache cache)
{
    /// <summary>当前参数所属的租户。</summary>
    public long TenantId => db.Context.Owner;
    private sealed record CachedValue(long TenantId, bool IsSecret, string DefaultValue);
    private sealed record Snapshot(Dictionary<string, CachedValue> Values);
    private Snapshot? snapshot;

    private Snapshot Load()
    {
        var store = db.Context;
        Snapshot Read() => new(store.Effective<Parameter>().Where(p => p.BuiltIn)
            .ToDictionary(p => p.Code, p => new CachedValue(p.TenantId, p.IsSecret, p.DefaultValue)));
        if (store.Db.Ado.Transaction != null || store.Global.Db.Ado.Transaction != null) return Read();
        var key = cache.Key(store.Owner, $"params:{store.Revision!.Stamp(store.Owner)}");
        return cache.Read(key, cfg.Number("Redis:DictionaryCacheSeconds"), Read);
    }

    /// <summary>开启新的读取轮次，下一次访问会重新核对数据库修订号。</summary>
    public void Refresh() => snapshot = null;

    private long snapshotOwner;
    private CachedValue? Row(string code)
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
            ? secrets.Reveal($"{row.TenantId}:parameter:{code}", row.DefaultValue) : "";
    }

    /// <summary>仅区划同步允许租户未设置密钥时使用全局密钥，密文按所属租户解密。</summary>
    public string AmapKey()
    {
        var row = Row(ParameterSeed.AmapKey);
        if (row is not { IsSecret: true, DefaultValue.Length: > 0 }) throw new Fault(ErrorCodes.RegionAmapKeyMissing);
        return secrets.Reveal($"{row.TenantId}:parameter:{ParameterSeed.AmapKey}", row.DefaultValue);
    }

    /// <summary>当前调度时区。</summary>
    public TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(Text("log_archive.zone"));

    /// <summary>恢复计划时仅清除仍与该计划联动的审批间隔覆盖。</summary>
    public void RestoreApprovalInterval(string expression)
    {
        var store = db.Context;
        var interval = store.Effective<Parameter>(p => p.Code == ParameterSeed.ApprovalInterval).Single();
        if (!interval.IsOverridden || expression != interval.DefaultValue + "ms") return;
        store.Reset(interval);
        Refresh();
    }
}
