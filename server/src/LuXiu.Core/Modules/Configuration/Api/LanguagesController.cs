using Microsoft.AspNetCore.Authorization;

/// <summary>语种管理接口。</summary>
[Route("api/v1/languages")]
public sealed partial class LanguagesController(Database db, LanguageService service, Access access) : Api
{
    private const string Permission = "languages.manage";

    /// <summary>列出已启用的语种与格式偏好。</summary>
    [HttpGet("active"), AllowAnonymous]
    public Result<ActiveLanguage[]> Active(string? host, long? tenantId, string? tenantCode = null) => Send(service.Available(ContextTenant(host, tenantId, tenantCode)));
    private Tenant? ContextTenant(string? host, long? tenantId, string? tenantCode)
    {
        if (access.Tenant != null) return access.Tenant;
        var domain = (host ?? Request.Host.Host).Split(':')[0].Trim().ToLowerInvariant();
        var tenant = domain == "" ? null : db.Main.Rows<Tenant>().First(t => t.Host == domain);
        if (tenant == null && !string.IsNullOrWhiteSpace(tenantCode))
            tenant = db.Main.Rows<Tenant>().First(t => t.Code == tenantCode) ?? throw Fault.Missing();
        tenant ??= db.Main.Get<Tenant>(tenantId ?? Store.Platform);
        db.SelectTenant(tenant);
        return tenant;
    }

    /// <summary>分页查询语种。</summary>
    [HttpGet, RequirePermission(Permission)]
    public Result<Page<Language>> List([FromQuery] Query query, bool? active)
    {
        var key = query.Text;
        return Send(query.Read(db.Context.Rows<Language>().WhereIF(active.HasValue, l => l.Active == active)
            .WhereIF(key != "", l => l.Name.Contains(key) || l.Code.Contains(key))));
    }

    /// <summary>查看语种设置。</summary>
    [HttpGet("{id:long}"), RequirePermission(Permission)]
    public Result<Language> Detail(long id) => Send(db.Context.Get<Language>(id));
    /// <summary>新增语种。</summary>
    [HttpPost, RequirePermission(Permission)]
    public Result<Language> Create(LanguageInput input) => Send(service.Save(null, input));
    /// <summary>更新语种与显示格式。</summary>
    [HttpPut("{id:long}"), RequirePermission(Permission)]
    public Result<Language> Update(long id, LanguageInput input) => Send(service.Save(id, input));
    /// <summary>删除未被引用的非内置语种。</summary>
    [HttpDelete("{id:long}"), RequirePermission(Permission)]
    public Result<bool> Delete(long id)
    {
        service.Delete(id);
        return Done();
    }
    /// <summary>拉取已发布的界面词条。</summary>
    [AllowAnonymous, HttpGet("{code}/bundle")]
    public Result<LanguageBundle> Bundle(string code, string? host, long? tenantId, string? tenantCode)
    {
        if (!service.Available(ContextTenant(host, tenantId, tenantCode)).Any(l => l.Code == code)) throw Fault.Missing();
        return Send(service.Read(code, false));
    }
    /// <summary>读取语种草稿。</summary>
    [HttpGet("{code}/draft"), RequirePermission(Permission)]
    public Result<LanguageBundle> Draft(string code) => Send(service.Read(code, true));
    /// <summary>保存界面词条草稿。</summary>
    [HttpPut("{code}/draft"), RequirePermission(Permission)]
    public Result<LanguageBundle> Edit(string code, DraftChange input) => Send(service.Change(code, input.Version, input.Texts));
    /// <summary>发布草稿。</summary>
    [HttpPost("{code}/publish"), RequirePermission(Permission)]
    public Result<LanguageBundle> Publish(string code, PublishChange input) => Send(service.Change(code, input.Version, null));
    /// <summary>读取企业配置的语种集合。</summary>
    [HttpGet("tenant"), RequirePermission("settings.view", "settings.manage")]
    public Result<LanguageSet> Selected() => Send(new LanguageSet(access.Tenant.LanguageCodes ?? []));
    /// <summary>保存企业语种集合。</summary>
    [HttpPut("tenant"), RequirePermission("settings.manage")]
    public Result<LanguageSet> Set(LanguageSet input) => Send(service.Configure(access.Tenant, input));
    /// <summary>读取本人的语种偏好。</summary>
    [HttpGet("/api/v1/account/language")]
    public Result<PreferredLanguage> Preference() => Send(new PreferredLanguage(access.User.LanguageCode));
    /// <summary>保存下次登录使用的语种偏好。</summary>
    [HttpPut("/api/v1/account/language")]
    public Result<PreferredLanguage> Prefer(PreferredLanguage input)
    {
        if (access.User.TenantId != access.Tenant.Id) throw Fault.Denied();
        if (!string.IsNullOrEmpty(input.Code) && !service.Available(access.Tenant).Any(l => l.Code == input.Code))
            throw new Fault(ErrorCodes.LanguageInvalid);
        access.User.LanguageCode = string.IsNullOrEmpty(input.Code) ? null : input.Code;
        access.Current.Atomic(() =>
        {
            access.Current.Save(access.User, access.User.Version);
            var uid = access.User.Id;
            var preference = access.Current.Rows<UserPreference>().First(p => p.UserId == uid);
            if (preference != null)
            {
                preference.Language = access.User.LanguageCode ?? "";
                access.Current.Save(preference, preference.Version);
            }
            return true;
        });
        return Preference();
    }
}
