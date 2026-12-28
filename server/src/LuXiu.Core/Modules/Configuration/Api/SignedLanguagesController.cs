/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class LanguagesController
{
    /// <summary>开放接口，启用语种。</summary>
    [HttpGet("/api/v1/open/languages"), OpenScope("languages.read")]
    public Result<ActiveLanguage[]> OpenLanguagesRead()
        => Active(null, null);
}
