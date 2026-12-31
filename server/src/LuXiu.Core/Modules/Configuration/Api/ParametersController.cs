/// <summary>租户系统参数接口。</summary>
[Route("api/v1/parameters")]
public sealed class ParametersController(ParameterService service, ParameterManagementService management) : Api
{
    private OutputLabels Labels => management.Labels(RequestLanguage.Resolve(Request));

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
    public Result<Parameter> Update(long id, ParameterInput input) => Send(management.Update(id, input, Labels));
    /// <summary>删除自定义参数。</summary>
    [HttpDelete("{id:long}"), RequirePermission("settings.manage")]
    public Result<bool> Delete(long id)
    {
        service.Delete(id);
        return Done();
    }
    /// <summary>恢复参数全局值。</summary>
    [HttpPost("{id:long}/reset"), RequirePermission("settings.manage")]
    public Result<Parameter> Reset(long id) => Send(management.Reset(id, Labels));
}
