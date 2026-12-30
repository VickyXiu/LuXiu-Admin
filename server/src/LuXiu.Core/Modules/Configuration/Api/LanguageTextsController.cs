/// <summary>业务字段与错误码翻译接口。</summary>
[Route("api/v1/lang-texts"), RequirePermission("languages.manage")]
public sealed class LanguageTextsController(Database db, LanguageService service) : Api
{
    /// <summary>列出可翻译的错误提示。</summary>
    [HttpGet("error-options")]
    public Result<TranslationErrorOption[]> ErrorOptions()
    {
        var english = English;
        return Send(ErrorCatalog.All.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new TranslationErrorOption(entry.Key, english ? entry.Value.English : entry.Value.Chinese))
            .ToArray());
    }

    /// <summary>分页查询译文。</summary>
    [HttpGet]
    public Result<Page<LangText>> List([FromQuery] Query query, string? entityName, long? entityId, string? fieldName, string? langCode)
    {
        var key = query.Text;
        return Send(query.Read(db.Context.Rows<LangText>().WhereIF(entityId.HasValue, t => t.EntityId == entityId)
            .WhereIF(!string.IsNullOrEmpty(entityName), t => t.EntityName == entityName)
            .WhereIF(!string.IsNullOrEmpty(fieldName), t => t.FieldName == fieldName)
            .WhereIF(!string.IsNullOrEmpty(langCode), t => t.LangCode == langCode)
            .WhereIF(key != "", t => t.Content.Contains(key) || t.EntityName.Contains(key) || t.FieldName.Contains(key))));
    }

    /// <summary>读取单条译文。</summary>
    [HttpGet("{id:long}")]
    public Result<LangText> Detail(long id) => Send(db.Context.Get<LangText>(id));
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
