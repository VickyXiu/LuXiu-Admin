/// <summary>租户内个人偏好同步。</summary>
[Route("api/v1/account/preferences")]
public sealed class PreferencesController(AccountPreferenceService preferences) : Api
{
    /// <summary>读取当前租户内的个人偏好。</summary>
    [HttpGet, ResponseCache(NoStore = true)]
    public Result<PreferenceInput> Read() => Send(preferences.Read());

    /// <summary>保存个人偏好，语种变更在下次登录使用。</summary>
    [HttpPut]
    public Result<PreferenceInput> Save(PreferenceInput input) => Send(preferences.Save(input));
}
