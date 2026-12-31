namespace LuXiu.Core;

/// <summary>验证可翻译业务字段及菜单或字典权限后读写译文。</summary>
public sealed class ContentTranslationService(Access access, Database db, LanguageService service, DictionaryService dict)
{
    private void Check(string entity, long id, string field)
    {
        if (!TranslationKeys.IsContentField(entity, id, field)) throw new Fault(ErrorCodes.TranslationInvalid);
        switch (entity)
        {
            case "SysMenu":
                access.Require("menus.manage");
                if (!access.Available.Any(m => m.Id == id)) throw Fault.Denied();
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
    public List<LangText> Read(string entityName, long entityId, string fieldName)
    {
        Check(entityName, entityId, fieldName);
        return db.Context.Effective<LangText>(t => t.EntityName == entityName && t.EntityId == entityId && t.FieldName == fieldName);
    }
    /// <summary>按语种批量维护企业内容译文，空白删除。</summary>
    public List<LangText> Batch(TranslationBatch input)
    {
        Check(input.EntityName, input.EntityId, input.FieldName);
        return service.Batch(input);
    }

    internal TranslationErrorOption[] ErrorOptions(bool english) => ErrorCatalog.All.OrderBy(entry => entry.Key, StringComparer.Ordinal)
        .Select(entry => new TranslationErrorOption(entry.Key, english ? entry.Value.English : entry.Value.Chinese))
        .ToArray();

    internal Page<LangText> List(Query query, string? entityName, long? entityId, string? fieldName, string? langCode, string language)
    {
        var key = query.Text;
        var page = query.Memory(service.Texts().Where(t =>
            (!entityId.HasValue || t.EntityId == entityId) && (string.IsNullOrEmpty(entityName) || t.EntityName == entityName) &&
            (string.IsNullOrEmpty(fieldName) || t.FieldName == fieldName) && (string.IsNullOrEmpty(langCode) || t.LangCode == langCode) &&
            (key == "" || t.Content.Contains(key) || t.EntityName.Contains(key) || t.FieldName.Contains(key))), "id");
        service.LabelTargets(page.Items, language, dict);
        return page;
    }

    internal LangText Detail(long id, string language)
    {
        var row = service.Text(id);
        service.LabelTargets([row], language, dict);
        return row;
    }
}
