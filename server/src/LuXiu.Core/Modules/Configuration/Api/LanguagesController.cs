using Microsoft.AspNetCore.Authorization;

/// <summary>语种管理接口。</summary>
[Route("api/v1/languages")]
public sealed partial class LanguagesController(LanguageService service, LoginEntryService entry, AccountPreferenceService preferences) : Api
{
    private const string Permission = "languages.manage";

    /// <summary>列出已启用的语种与格式偏好。</summary>
    [HttpGet("active"), AllowAnonymous]
    public Result<ActiveLanguage[]> Active(string? host, long? tenantId, string? tenantCode = null) => Send(service.Available(entry.ContextTenant(Request.Host.Host, host, tenantId, tenantCode)));

    /// <summary>分页查询语种。</summary>
    [HttpGet, RequirePermission(Permission)]
    public Result<Page<Language>> List([FromQuery] Query query, bool? active) => Send(service.List(query, active));

    /// <summary>查看语种设置。</summary>
    [HttpGet("{id:long}"), RequirePermission(Permission)]
    public Result<Language> Detail(long id) => Send(service.Detail(id));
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
    public Result<LanguageBundle> Bundle(string code, string? host, long? tenantId, string? tenantCode) => Send(service.Bundle(code, entry.ContextTenant(Request.Host.Host, host, tenantId, tenantCode)));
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
    public Result<LanguageSet> Selected() => Send(service.Selected());
    /// <summary>保存企业语种集合。</summary>
    [HttpPut("tenant"), RequirePermission("settings.manage")]
    public Result<LanguageSet> Set(LanguageSet input) => Send(service.Set(input));
    /// <summary>读取本人的语种偏好。</summary>
    [HttpGet("/api/v1/account/language")]
    public Result<PreferredLanguage> Preference() => Send(preferences.Preference());
    /// <summary>保存下次登录使用的语种偏好。</summary>
    [HttpPut("/api/v1/account/language")]
    public Result<PreferredLanguage> Prefer(PreferredLanguage input) => Send(preferences.Prefer(input));

    /// <summary>恢复企业语言目录设置。</summary>
    [HttpPost("{id:long}/reset"), RequirePermission(Permission)]
    public Result<Language> Reset(long id) => Send(service.Reset(id));

    /// <summary>恢复界面词条。省略 key 时恢复整包，包含已发布版本和草稿。</summary>
    [HttpPost("{code}/bundle/reset"), RequirePermission(Permission)]
    public Result<LanguageBundle> Restore(string code, string? key, int? version) => Send(service.Restore(code, key, version));
}
