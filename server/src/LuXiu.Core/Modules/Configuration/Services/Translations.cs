using Microsoft.Extensions.Caching.Memory;

namespace LuXiu.Core;

/// <summary>按语种和字段批量加载动态译文。</summary>
public sealed class Translations(Database db, IMemoryCache cache, IDictionaryRevision revision, IConfiguration cfg)
{
    // Cache only immutable projections. The shared revision also invalidates translations on other nodes.
    private readonly Dictionary<long, long> stamps = [];
    private long Stamp => stamps.TryGetValue(db.Context.Owner, out var stamp) ? stamp :
        stamps[db.Context.Owner] = revision.Read(db.Context.Owner);
    /// <summary>失效译文缓存。</summary>
    internal void ResetRequest() => stamps.Clear();

    /// <summary>查询启用语种。</summary>
    public ActiveLanguage[] Active() => cache.GetOrCreate((db.Context.Owner, "languages", Stamp), entry =>
    {
        entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(cfg.Number("Localization:CacheSeconds"));
        return db.Context.Rows<Language>().Where(l => l.Active).OrderBy(l => l.Id).ToList()
            .Select(l => new ActiveLanguage(l.Code, l.Name, l.Direction, l.DateFormat, l.TimeFormat, l.WeekStart) { IsDefault = l.IsDefault, PublishedVersion = l.PublishedVersion }).ToArray();
    })!;

    /// <summary>解析请求的有效语种。</summary>
    public string Resolve(IEnumerable<string> preferences, IReadOnlyCollection<string> excluded) =>
        RequestLanguage.Select(preferences, Active().Select(l => l.Code), Active().FirstOrDefault(l => l.IsDefault)?.Code ?? LanguageSeed.DefaultCode(cfg), excluded);

    private Dictionary<long, string> Lookup(string entity, string field, string language, IEnumerable<long> ids)
    {
        var result = new Dictionary<long, string>();
        List<long> missing = [];
        var generation = Stamp;
        foreach (var id in ids.Distinct())
        {
            if (!cache.TryGetValue((db.Context.Owner, generation, language, entity, field, id), out string? value)) missing.Add(id);
            else if (!string.IsNullOrWhiteSpace(value)) result[id] = value;
        }
        foreach (var batch in missing.Chunk(500))
        {
            var rows = db.Context.Rows<LangText>().Where(x => x.LangCode == language && x.EntityName == entity &&
                x.FieldName == field && batch.Contains(x.EntityId)).ToList();
            foreach (var row in rows)
                if (!string.IsNullOrWhiteSpace(row.Content)) result[row.EntityId] = row.Content;
            foreach (var id in batch)
                cache.Set((db.Context.Owner, generation, language, entity, field, id), result.GetValueOrDefault(id, ""), TimeSpan.FromSeconds(cfg.Number("Localization:CacheSeconds")));
        }
        return result;
    }

    /// <summary>查找错误码译文。</summary>
    public string? Error(string code, string language) => Lookup("SysErrorCode", code, language, [0]).GetValueOrDefault(0);

    /// <summary>应用菜单标题译文。</summary>
    public List<Menu> Menus(List<Menu> roots, string language)
    {
        static IEnumerable<Menu> Nodes(List<Menu> menus) => menus.SelectMany(m => Nodes(m.Children).Prepend(m));
        var nodes = Nodes(roots).ToList();
        var labels = Lookup("SysMenu", "title", language, nodes.Select(m => m.Id));
        var english = RequestLanguage.IsEnglish(language);
        foreach (var menu in nodes)
            if (labels.TryGetValue(menu.Id, out var title))
            {
                menu.Title = title;
                menu.HasCustomTranslation = true;
            }
            else if (english && !menu.HasCustomTranslation) menu.Title = BuiltInLabels.Title(menu);
        return roots;
    }

    /// <summary>应用字典类型译文。</summary>
    public void Types(List<DictType> types, string language)
    {
        var names = Lookup("SysDictType", "name", language, types.Select(t => t.Id));
        var english = RequestLanguage.IsEnglish(language);
        foreach (var type in types)
            type.Name = names.TryGetValue(type.Id, out var name) ? name : english ? BuiltInLabels.TypeName(type) : type.Name;
    }

    /// <summary>应用字典项译文。</summary>
    public void Items(IEnumerable<DictItem> items, string language)
    {
        var rows = items as ICollection<DictItem> ?? items.ToArray();
        if (rows.Count == 0) return;
        var labels = Lookup("SysDictData", "label", language, rows.Select(i => i.Id));
        var english = RequestLanguage.IsEnglish(language);
        foreach (var item in rows)
            item.Label = labels.TryGetValue(item.Id, out var label) ? label : english ? BuiltInLabels.Option(item) : item.Label;
    }
}
