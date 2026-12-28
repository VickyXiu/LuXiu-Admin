/// <summary>当前企业拥有的菜单与字典内容译文。</summary>
[Route("api/v1/content-translations")]
public sealed class ContentTranslationsController(Access access, Database db, LanguageService service, DictionaryService dict) : Api
{
    private void Check(string entity, long id, string field)
    {
        if (!TranslationKeys.IsContentField(entity, id, field)) throw new Fault(ErrorCodes.TranslationInvalid);
        switch (entity)
        {
            case "SysMenu":
                access.Require("menus.manage");
                access.Current.Get<Menu>(id);
                break;
            case "SysDictType":
                access.Require("dict.manage");
                dict.Type(id);
                break;
            case "SysDictData":
                access.Require("dict.manage");
                dict.Get(id);
                break;
            default: throw new Fault(ErrorCodes.TranslationInvalid);
        }
    }
    /// <summary>读取本企业内容的译文。</summary>
    [HttpGet]
    public Result<List<LangText>> Read(string entityName, long entityId, string fieldName)
    {
        Check(entityName, entityId, fieldName);
        return Send(db.Context.Rows<LangText>().Where(t => t.EntityName == entityName && t.EntityId == entityId && t.FieldName == fieldName).ToList());
    }
    /// <summary>按语种批量维护企业内容译文，空白删除。</summary>
    [HttpPut]
    public Result<List<LangText>> Batch(TranslationBatch input)
    {
        Check(input.EntityName, input.EntityId, input.FieldName);
        return Send(service.Batch(input));
    }
}
