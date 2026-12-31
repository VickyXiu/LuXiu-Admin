using System.Globalization;

namespace LuXiu.Core;

/// <summary>当前租户系统参数。</summary>
public sealed class ParameterService(Database db, SecretValueService secrets, IConfiguration cfg, RuntimeSettingService runtimeSettings, ScheduleSettingService schedules)
{
    /// <summary>受控预览媒体类型清单。</summary>
    public string PreviewMediaTypes => runtimeSettings.Text("file.preview_media_types");

    /// <summary>普通列表的当前租户分页上限。</summary>
    public int MaximumPageSize => runtimeSettings.Number("pagination.max_size");

    /// <summary>当前租户的报表和打印限额。</summary>
    public int Limit(string code)
    {
        return runtimeSettings.Number(code);
    }

    /// <summary>最小密码长度参数编码。</summary>
    public const string PasswordMinimum = ParameterSeed.PasswordMinimum;
    /// <summary>读取密码最小长度。</summary>
    public static int MinPassword(Store main, IConfiguration cfg)
    {
        var raw = main.Effective<Parameter>(p => p.Code == PasswordMinimum).SingleOrDefault()?.DefaultValue;
        return ParameterSeed.Number(cfg, PasswordMinimum, raw);
    }

    /// <summary>最小密码长度。</summary>
    public int PasswordLength => MinPassword(Main, cfg);

    /// <summary>上传大小限制参数编码。</summary>
    public const string MaxUpload = ParameterSeed.MaxUpload;
    private Store Main => db.Context;

    /// <summary>分页查询当前租户参数。</summary>
    public Page<Parameter> List(Query query, string? groupCode, bool tenant, OutputLabels labels)
    {
        var key = query.Text;
        var rows = Main.Effective<Parameter>().Where(p => (!tenant || p.IsTenantOverridable) &&
            (string.IsNullOrEmpty(groupCode) || p.GroupCode == groupCode) &&
            (key == "" || p.Code.Contains(key) || p.Name.Contains(key)));
        var page = query.Memory(rows, "id");
        foreach (var row in page.Items) Describe(row, labels);
        if (labels.English)
            foreach (var row in page.Items.Where(p => p.BuiltIn)) row.Name = BuiltInLabels.Parameter(row);
        return page;
    }

    private string Encode(Parameter row, string? input, string old, string purpose)
    {
        if (row.Code == ParameterSeed.AmapKey && input != null && !ParameterSeed.Accepts(row.Code, input))
            throw new Fault(ErrorCodes.ParameterInvalid);
        if (row.IsSecret && SecretValueService.Keep(input)) return old;
        var value = Optional(input, 16000);
        bool valid = row.ValueType switch
        {
            "STRING" => true,
            "BOOLEAN" => bool.TryParse(value, out _),
            "NUMBER" => decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _),
            "JSON" => ValidJson(value),
            _ => false
        };
        if (!valid || row.BuiltIn && !ParameterSeed.Accepts(row.Code, value))
            throw new Fault(ErrorCodes.ParameterInvalid);
        return row.IsSecret ? secrets.Protect(purpose, value, old) : value;
    }

    private static bool ValidJson(string value)
    {
        try { using var parsed = JsonDocument.Parse(value); return true; }
        catch (JsonException) { return false; }
    }

    /// <summary>保存参数定义和默认值。</summary>
    public Parameter Save(long? id, ParameterInput input, OutputLabels? labels = null)
    {
        var row = id.HasValue ? Main.Setting<Parameter>(id.Value) : new Parameter();
        if (input.ValueType is not ("NUMBER" or "BOOLEAN" or "STRING" or "JSON")) throw new Fault(ErrorCodes.ParameterInvalid);
        if (id.HasValue && (input.Code != row.Code || Present(input.IsSecret) != row.IsSecret ||
            input.ValueType != row.ValueType || row.BuiltIn && Present(input.IsTenantOverridable) != row.IsTenantOverridable))
            throw new Fault(ErrorCodes.ParameterProtected);
        if (Main.Owner != Store.System && row.BuiltIn)
        {
            if (!row.IsTenantOverridable) throw new Fault(ErrorCodes.ParameterOverrideForbidden);
            if (row.IsSecret && SecretValueService.Keep(input.DefaultValue)) return Describe(row, labels);
            row.DefaultValue = Encode(row, input.DefaultValue, row.IsOverridden ? row.DefaultValue : "", $"{Main.Owner}:parameter:{row.Code}");
            return Describe(Update(row, input.Version), labels);
        }
        row.Code = Key(input.Code);
        if (!id.HasValue && Main.Effective<Parameter>(p => p.Code == row.Code).Count > 0) throw Fault.Duplicate();
        if (Main.Owner != Store.System && row.Code == "mail.capture_folder" && !string.IsNullOrWhiteSpace(input.DefaultValue))
            throw new Fault(ErrorCodes.ParameterProtected);
        row.Name = Required(input.Name, 100);
        row.GroupCode = Required(input.GroupCode, 64);
        row.IsTenantOverridable = Present(input.IsTenantOverridable);
        row.ValueType = input.ValueType;
        row.IsSecret = Present(input.IsSecret);
        row.Description = Optional(input.Description, 500);
        row.DefaultValue = Encode(row, input.DefaultValue, row.DefaultValue, $"{Main.Owner}:parameter:{row.Code}");
        return Describe(id.HasValue ? Update(row, input.Version) : Main.Add(row), labels);
    }

    private Parameter Update(Parameter row, int? version)
    {
        if (!row.BuiltIn) return Main.SaveSetting(row, version);
        var saved = Main.Atomic(() =>
        {
            Main.SaveSetting(row, version);
            if (row.Code.StartsWith("captcha.", StringComparison.Ordinal))
            {
                var options = Main.Effective<Parameter>(p => p.BuiltIn && p.Code.StartsWith("captcha."))
                    .ToList().ToDictionary(p => p.Code, p => p.DefaultValue);
                if (options.GetValueOrDefault("captcha.enabled") == "1" && options.GetValueOrDefault("captcha.mode") == "TURNSTILE"
                    && (string.IsNullOrWhiteSpace(options.GetValueOrDefault("captcha.site_key")) ||
                        string.IsNullOrWhiteSpace(options.GetValueOrDefault("captcha.secret"))))
                    throw new Fault(ErrorCodes.ParameterInvalid);
            }
            if (row.Code is "mail.delivery_interval_ms" or ParameterSeed.ApprovalInterval or "log_archive.zone")
                schedules.Apply(row.Code, row.DefaultValue);
            return row;
        });
        runtimeSettings.Refresh();
        return saved;
    }

    /// <summary>移除企业参数覆盖，立即使用当前全局值。</summary>
    public Parameter Reset(long id, OutputLabels labels)
    {
        var row = Main.Setting<Parameter>(id);
        if (!row.IsTenantOverridable) throw new Fault(ErrorCodes.ParameterOverrideForbidden);
        Main.Atomic(() =>
        {
            Main.Reset(row);
            if (row.Code == ParameterSeed.ApprovalInterval) schedules.RestoreApprovalSchedule(row.DefaultValue);
            return true;
        });
        runtimeSettings.Refresh();
        return Detail(id, labels);
    }

    // 手工调整过的表达式、启停状态和错过执行策略不随参数重置丢失。

    /// <summary>删除允许移除的参数。</summary>
    public void Delete(long id)
    {
        var row = Main.Setting<Parameter>(id);
        if (row.BuiltIn) throw new Fault(ErrorCodes.ParameterProtected);
        // Reserve deleted codes so a new definition cannot inherit an old tenant's override.
        Main.Remove(row);
    }

    private EffectiveParameter Map(Parameter row)
    {
        var value = row.DefaultValue;
        if (row.BuiltIn && !row.IsSecret)
        {
            if (row.Code == ParameterSeed.SiteTitle) value = ResolveTitle(row.DefaultValue, null);
            if (row.Code.StartsWith("print.", StringComparison.Ordinal) || row.Code.StartsWith("report.", StringComparison.Ordinal))
                value = Math.Min(runtimeSettings.Number(row.Code), ParameterSeed.Number(cfg, row.Code, row.DefaultValue, null))
                    .ToString(CultureInfo.InvariantCulture);
            if (row.Code == ParameterSeed.PageSize)
                value = ResolvePageSize(MaximumPageSize, row.DefaultValue, null)
                    .ToString(CultureInfo.InvariantCulture);
        }
        return new(row.Code, row.Name, row.GroupCode, row.ValueType, row.DisplayValue,
            row.IsSecret ? Parameter.Mask(value) : value, row.IsOverridden, row.IsSecret,
            row.IsSecret && value.Length > 0, row.Version, row.Description)
        {
            BuiltInValue = row.BuiltInValue, AllowedValues = row.AllowedValues, OptionLabels = row.OptionLabels,
            MinValue = row.MinValue, MaxValue = row.MaxValue
        };
    }

    /// <summary>查询租户生效值。</summary>
    public Page<EffectiveParameter> TenantList(Query query, string? groupCode, OutputLabels labels)
    {
        var page = List(query, groupCode, true, labels);
        return new(page.Items.Select(Map).ToList(), page.Total, page.PageNumber, page.PageSize);
    }

    /// <summary>按编码编辑本租户参数。</summary>
    public EffectiveParameter Override(string code, OverrideValue input, OutputLabels? labels = null)
    {
        var row = Main.Effective<Parameter>(p => p.Code == code).SingleOrDefault() ?? throw Fault.Missing();
        if (!row.IsTenantOverridable) throw new Fault(ErrorCodes.ParameterOverrideForbidden);
        if (row.IsSecret && SecretValueService.Keep(input.Value)) return Map(Describe(row, labels));
        row.DefaultValue = Encode(row, input.Value, row.TenantId == Main.Owner ? row.DefaultValue : "", $"{Main.Owner}:parameter:{row.Code}");
        return Map(Describe(Update(row, input.Version), labels));
    }

    /// <summary>当前租户上传上限。</summary>
    public int MaxFileBytes()
    {
        var raw = Main.Effective<Parameter>(p => p.Code == MaxUpload).SingleOrDefault()?.DefaultValue;
        return ParameterSeed.Number(cfg, MaxUpload, raw) * 1024 * 1024;
    }

    /// <summary>只读取允许公开的内置站点标题，不通过匿名品牌接口返回自定义或敏感参数。</summary>
    public string SiteTitle(IWorkspace tenant)
    {
        return Resolve(db.Main, cfg, db.For(tenant), ParameterSeed.SiteTitle);
    }

    /// <summary>品牌标题为空时使用当前租户的站点标题。</summary>
    public string BrandTitle(IWorkspace tenant) => string.IsNullOrWhiteSpace(tenant.Title) ? SiteTitle(tenant) : tenant.Title;

    private string ResolveTitle(string? value, string? _) => value ?? ParameterSeed.Initial(cfg, ParameterSeed.SiteTitle);
    private int ResolvePageSize(int maximum, string? value, string? _) =>
        Math.Min(maximum, ParameterSeed.Number(cfg, ParameterSeed.PageSize, value));
    /// <summary>当前租户分页大小。</summary>
    public int DefaultPageSize(int maximum) => ResolvePageSize(maximum, Policy(ParameterSeed.PageSize), null);

    private Parameter Describe(Parameter row, OutputLabels? labels)
    {
        ParameterSeed.Describe(row, cfg);
        if (labels != null && row.AllowedValues is { Length: > 0 } options)
            row.OptionLabels = options.ToDictionary(value => value, value => labels.ParameterOption(row.Code, value));
        return row;
    }
    /// <summary>参数定义与当前内置值。</summary>
    public Parameter Detail(long id, OutputLabels? labels = null) => Describe(Main.Setting<Parameter>(id), labels);
    /// <summary>在已认证租户中解析策略。</summary>
    public string Policy(string code) => Resolve(Main, cfg, null, code);
    /// <summary>供匿名登录和定时任务按实际目标租户读取。</summary>
    public static string Resolve(Store main, IConfiguration config, Store? local, string code)
    {
        var row = (local ?? main).Effective<Parameter>(p => p.Code == code && p.BuiltIn && !p.IsSecret).SingleOrDefault();
        var choice = row?.DefaultValue;
        if (choice == null || code == ParameterSeed.SiteTitle && string.IsNullOrWhiteSpace(choice))
            choice = ParameterSeed.Initial(config, code);
        if (!ParameterSeed.Accepts(code, choice)) throw new Fault(ErrorCodes.ParameterInvalid);
        return choice;
    }
    internal string? SetPassword(Store? store, User user, string? value, bool temporary)
    {
        int Read(string code) => int.Parse(Resolve(Main, cfg, store, code), CultureInfo.InvariantCulture);
        return Input.Password(user, value, temporary, PasswordLength,
            store?.TenantId == Store.System ? null : Read("auth.minimum_score"), temporary ? Read("auth.temporary_minutes") : null);
    }

    /// <summary>按认证的目标数据域取得失败次数和锁定分钟数。</summary>
    public static (int Attempts, int Minutes) LockLimits(Store store, IConfiguration cfg)
    {
        var entries = store.Effective<Parameter>(p => p.Code == ParameterSeed.Attempts || p.Code == ParameterSeed.LockMinutes)
            .ToDictionary(p => p.Code, p => p.DefaultValue);
        int Read(string key) => ParameterSeed.Number(cfg, key, entries.GetValueOrDefault(key));
        return (Read(ParameterSeed.Attempts), Read(ParameterSeed.LockMinutes));
    }
}
