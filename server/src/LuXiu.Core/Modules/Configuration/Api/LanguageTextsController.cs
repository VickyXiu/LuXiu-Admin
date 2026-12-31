/// <summary>业务字段与错误码翻译接口。</summary>
[Route("api/v1/lang-texts"), RequirePermission("languages.manage")]
public sealed class LanguageTextsController(LanguageService service, ContentTranslationService translations) : Api
{
    /// <summary>列出可翻译的菜单节点。</summary>
    [HttpGet("menu-options")]
    public Result<TranslationMenuOption[]> MenuOptions() => Send(service.MenuOptions(RequestLanguage.Resolve(Request)));

    /// <summary>列出可翻译的错误提示。</summary>
    [HttpGet("error-options")]
    public Result<TranslationErrorOption[]> ErrorOptions() => Send(translations.ErrorOptions(English));

    /// <summary>分页查询译文。</summary>
    [HttpGet]
    public Result<Page<LangText>> List([FromQuery] Query query, string? entityName, long? entityId, string? fieldName, string? langCode) => Send(translations.List(query, entityName, entityId, fieldName, langCode, RequestLanguage.Resolve(Request)));

    /// <summary>读取单条译文。</summary>
    [HttpGet("{id:long}")]
    public Result<LangText> Detail(long id) => Send(translations.Detail(id, RequestLanguage.Resolve(Request)));
    /// <summary>新增字段译文。</summary>
    [HttpPost]
    public Result<LangText> Create(TranslationInput input) => Send(service.SaveText(null, input));
    /// <summary>修改字段译文。</summary>
    [HttpPut("{id:long}")]
    public Result<LangText> Update(long id, TranslationInput input) => Send(service.SaveText(id, input));
    /// <summary>删除字段译文。</summary>
    [HttpDelete("{id:long}")]
    public Result<bool> Delete(long id)
    {
        service.DeleteText(id);
        return Done();
    }
    /// <summary>批量保存同一字段的多语种译文，空白内容表示删除。</summary>
    [HttpPut("batch")]
    public Result<List<LangText>> Batch(TranslationBatch input) => Send(service.Batch(input));
}
