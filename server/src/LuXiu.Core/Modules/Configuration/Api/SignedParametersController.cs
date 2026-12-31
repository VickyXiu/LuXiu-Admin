/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed class SignedParametersController(ParameterService service, DictionaryService dictionaries, LanguageService languages) : Api
{
    private OutputLabels Labels => new(dictionaries, languages, RequestLanguage.Resolve(Request), ["orgType"]);

    /// <summary>开放接口，参数列表。</summary>
    [HttpGet("/api/v1/open/params"), OpenScope("tenant.parameter.list")]
    public Result<Page<EffectiveParameter>> OpenTenantParameterList([FromQuery] Query query, string? groupCode)
        => Send(service.TenantList(query, groupCode, Labels));

    /// <summary>开放接口，覆盖参数。</summary>
    [HttpPut("/api/v1/open/params/{code}"), OpenScope("tenant.parameter.update")]
    public Result<EffectiveParameter> OpenTenantParameterUpdate(string code, OverrideValue input)
        => Send(service.Override(code, input, Labels));
}
