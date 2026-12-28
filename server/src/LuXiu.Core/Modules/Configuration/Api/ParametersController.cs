/// <summary>租户系统参数接口。</summary>
[Route("api/v1/parameters")]
public sealed class ParametersController(Parameters service, Database db, RefreshTickets tickets,
    DictionaryService dictionaries, LanguageService languages) : Api
{
    private OutputLabels Labels => new(dictionaries, languages, RequestLanguage.Resolve(Request), ["orgType"]);

    /// <summary>分页查询系统参数，敏感值脱敏。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<Page<Parameter>> List([FromQuery] Query query, string? groupCode) => Send(service.List(query, groupCode, false, Labels));
    /// <summary>读取系统参数定义。</summary>
    [HttpGet("{id:long}"), RequirePermission("settings.view", "settings.manage")]
    public Result<Parameter> Detail(long id) => Send(service.Detail(id, Labels));
    /// <summary>新增参数及默认值。</summary>
    [HttpPost, RequirePermission("settings.manage")]
    public Result<Parameter> Create(ParameterInput input) => Send(service.Save(null, input, Labels));
    /// <summary>编辑参数定义和默认值。</summary>
    [HttpPut("{id:long}"), RequirePermission("settings.manage")]
    public Result<Parameter> Update(long id, ParameterInput input) => Changed(service.Save(id, input, Labels));
    /// <summary>删除自定义参数。</summary>
    [HttpDelete("{id:long}"), RequirePermission("settings.manage")]
    public Result<bool> Delete(long id)
    {
        service.Delete(id);
        return Done();
    }
    private Result<Parameter> Changed(Parameter row)
    {
        if (row.Code is "auth.session_limit" or "auth.session_limit_apply")
            if (service.Policy("auth.session_limit_apply") == "IMMEDIATE")
                tickets.Trim(db.Context.Owner, int.Parse(service.Policy("auth.session_limit")));
        return Send(row);
    }
}
