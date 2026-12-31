/// <summary>当前企业拥有的菜单与字典内容译文。</summary>
[Route("api/v1/content-translations")]
public sealed class ContentTranslationsController(ContentTranslationService translations) : Api
{
    /// <summary>读取本企业内容的译文。</summary>
    [HttpGet]
    public Result<List<LangText>> Read(string entityName, long entityId, string fieldName) => Send(translations.Read(entityName, entityId, fieldName));

    /// <summary>按语种批量维护企业内容译文，空白删除。</summary>
    [HttpPut]
    public Result<List<LangText>> Batch(TranslationBatch input) => Send(translations.Batch(input));
}
