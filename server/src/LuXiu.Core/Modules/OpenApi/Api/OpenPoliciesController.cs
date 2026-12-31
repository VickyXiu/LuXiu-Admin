/// <summary>当前租户管理开放端点及应用默认值。</summary>
[Route("api/v1/open-api")]
public sealed class OpenPoliciesController(OpenPolicyService service) : Api
{
    /// <summary>查看全部端点策略。</summary>
    [RequirePermission("settings.view", "settings.manage")]
    [HttpGet("settings")]
    public Result<List<EndpointPolicy>> Policies() => Send(service.Policies());
    /// <summary>按范围代码调整端点策略。</summary>
    [RequirePermission("settings.manage")]
    [HttpPut("settings/{code}")]
    public Result<EndpointPolicy> Update(string code, EndpointUpdate input) => Send(service.Update(code, input));
    /// <summary>读取本租户开放应用默认值。</summary>
    [RequirePermission("settings.view", "settings.manage")]
    [HttpGet("defaults")]
    public Result<OpenDefaults> Defaults() => Send(service.Defaults());
    /// <summary>修改本租户开放应用默认值。</summary>
    [RequirePermission("settings.manage")]
    [HttpPut("defaults")]
    public Result<OpenDefaults> UpdateDefaults(OpenDefaultsInput input) => Send(service.Update(input));

    /// <summary>恢复全局开放接口策略。</summary>
    [HttpPost("settings/{code}/reset"), RequirePermission("settings.manage")]
    public Result<EndpointPolicy> Reset(string code) => Send(service.Reset(code));

    /// <summary>恢复全局开放应用默认设置。</summary>
    [HttpPost("defaults/reset"), RequirePermission("settings.manage")]
    public Result<OpenDefaults> ResetDefaults() => Send(service.ResetDefaults());
}
