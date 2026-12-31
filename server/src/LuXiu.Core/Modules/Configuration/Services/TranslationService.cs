using System.Security.Cryptography;

namespace LuXiu.Core;

/// <summary>按语种和字段批量加载动态译文。</summary>
public sealed class TranslationService(Database db, BusinessCache cache, IDictionaryRevision revision, IConfiguration cfg)
{
    // Cache only immutable projections. The shared revision also invalidates translations on other nodes.
    private readonly Dictionary<long, string> stamps = [];
    private string Stamp => stamps.TryGetValue(db.Context.Owner, out var stamp) ? stamp :
        stamps[db.Context.Owner] = revision.Stamp(db.Context.Owner);
    /// <summary>失效译文缓存。</summary>
    internal void ResetRequest() => stamps.Clear();

    // 管理列表、语种详情和可选语种与界面包使用同一个发布版本。
    internal List<Language> Catalog()
    {
        var languages = db.Context.Effective<Language>();
        if (db.Context.Owner == Store.System) return languages;
        var publications = db.Context.Rows<InterfacePack>().Select(p => new { p.LanguageId, p.Publications })
            .ToList().ToDictionary(p => p.LanguageId, p => p.Publications);
        var global = languages.Any(l => l.IsOverridden)
            ? db.Main.Rows<Language>().Where(l => l.BuiltIn).ToList().ToDictionary(l => l.Id, l => l.PublishedVersion)
            : null;
        foreach (var language in languages.Where(l => l.BuiltIn))
        {
            var version = language.IsOverridden ? global![language.Id] : language.PublishedVersion;
            language.PublishedVersion = version + publications.GetValueOrDefault(language.Id);
        }
        return languages;
    }

    /// <summary>查询启用语种。</summary>
    public ActiveLanguage[] Active() => cache.Read(cache.Key(db.Context.Owner, $"lang:{Stamp}:active"),
        cfg.Number("Localization:CacheSeconds"), () => Catalog().Where(l => l.Active)
            .OrderByDescending(l => l.IsDefault).ThenBy(l => l.Id)
            .Select(l => new ActiveLanguage(l.Code, l.Name, l.Direction, l.DateFormat, l.TimeFormat, l.WeekStart)
            {
                IsDefault = l.IsDefault, PublishedVersion = l.PublishedVersion
            }).ToArray());

    /// <summary>解析请求的有效语种。</summary>
    public string Resolve(IEnumerable<string> preferences, IReadOnlyCollection<string> excluded) =>
        RequestLanguage.Select(preferences, Active().Select(l => l.Code), Active().FirstOrDefault(l => l.IsDefault)?.Code ?? LanguageSeed.DefaultCode(cfg), excluded);

    private Dictionary<long, string> Lookup(string entity, string field, string language, IEnumerable<long> ids)
    {
        var result = new Dictionary<long, string>();
        // 每批一次缓存往返，固定顺序让相同目标集共享命中，空结果也按修订号失效。
        foreach (var batch in ids.Distinct().Order().Chunk(500))
        {
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { language, entity, field, batch })));
            var key = cache.Key(db.Context.Owner, $"lang:{Stamp}:{hash}");
            var rows = cache.Read(key, cfg.Number("Localization:CacheSeconds"), () =>
                db.Context.Effective<LangText>(x => x.LangCode == language && x.EntityName == entity &&
                    x.FieldName == field && batch.Contains(x.EntityId))
                    .Where(x => !string.IsNullOrWhiteSpace(x.Content)).ToDictionary(x => x.EntityId, x => x.Content));
            foreach (var (id, value) in rows) result[id] = value;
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
