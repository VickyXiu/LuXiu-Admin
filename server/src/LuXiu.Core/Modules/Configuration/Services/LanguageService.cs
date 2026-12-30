using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>语种与字段译文维护。</summary>
public sealed class LanguageService(Database db, Translations translations, IEventPublisher events, PlatformSettings settings)
{
    private Store Main => db.Context;

    // Serialize catalog changes across instances, including concurrent attempts to disable the last two languages.
    private T Write<T>(Func<T> work)
    {
        var result = Main.Atomic(() =>
        {
            Main.Db.Updateable<Language>().SetColumns(l => l.Version == l.Version).Where(l => l.TenantId == Main.Owner && l.Code == "zh-CN").ExecuteCommand();
            var saved = work();
            events.Publish(Main, new CacheInvalidated());
            return saved;
        });
        translations.ResetRequest();
        return result;
    }

    /// <summary>保存语种设置。</summary>
    public Language Save(long? id, LanguageInput input) => Write(() =>
    {
        var row = id.HasValue ? Main.Get<Language>(id.Value) : new Language();
        var code = Required(input.Code, 32);
        if (!Regex.IsMatch(code, @"^[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*\z") ||
            input.Direction is not ("LTR" or "RTL") || Present(input.WeekStart) is < 0 or > 6)
            throw new Fault(ErrorCodes.LanguageInvalid);
        if (id.HasValue && row.Code != code) throw new Fault(ErrorCodes.LanguageProtected);
        if (!id.HasValue && Main.Rows<Language>().ToList().Any(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
            throw Fault.Duplicate();
        if (row.Active && !Present(input.Active)) CheckActive();
        if (input.IsDefault == true && !Present(input.Active) || row.IsDefault && (!Present(input.Active) || input.IsDefault == false))
            throw new Fault(ErrorCodes.LanguageProtected);
        if (input.IsDefault == true && !row.IsDefault)
        {
            foreach (var other in Main.Rows<Language>().Where(l => l.IsDefault).ToList())
            {
                other.IsDefault = false;
                Main.Save(other, other.Version);
            }
            row.IsDefault = true;
        }
        row.Code = code;
        row.Name = Required(input.Name, 100);
        row.IsoCode = Optional(input.IsoCode, 32);
        row.UrlCode = Optional(input.UrlCode, 32);
        row.Direction = Required(input.Direction);
        row.DateFormat = Optional(input.DateFormat, 64);
        row.TimeFormat = Optional(input.TimeFormat, 64);
        row.WeekStart = Present(input.WeekStart);
        row.Grouping = Optional(input.Grouping, 32);
        row.DecimalPoint = Optional(input.DecimalPoint, 8);
        row.ThousandsSep = Optional(input.ThousandsSep, 8);
        row.Active = Present(input.Active);
        return id.HasValue ? Main.Save(row, input.Version) : Main.Add(row);
    });

    private void CheckActive()
    {
        if (Main.Rows<Language>().Count(l => l.Active) <= 1) throw new Fault(ErrorCodes.LanguageLastActive);
    }

    /// <summary>删除非受保护语种。</summary>
    public void Delete(long id) => Write(() =>
    {
        var row = Main.Get<Language>(id);
        if (row.BuiltIn || row.IsDefault || row.PublishedVersion > 0) throw new Fault(ErrorCodes.LanguageProtected);
        if (Main.Rows<InterfacePack>().Any(p => p.LanguageId == id) ||
            db.Main.Get<Tenant>(Main.Owner).LanguageCodes?.Contains(row.Code) == true) throw new Fault(ErrorCodes.LanguageInUse);
        if (row.Active) CheckActive();
        if (Main.Rows<LangText>().Any(t => t.LangCode == row.Code)) throw new Fault(ErrorCodes.LanguageInUse);
        row.Code = "deleted-" + row.Id;
        Main.Remove(row);
        return true;
    });

    private void Validate(string entity, long id, string field, string lang)
    {
        TranslationKeys.Check(entity, id, field, lang);
        if (Main.Rows<Language>().First(l => l.Code == lang)?.Code != lang)
            throw new Fault(ErrorCodes.TranslationInvalid);
    }

    private LangText Assign(LangText row, TranslationInput input)
    {
        row.EntityName = input.EntityName;
        row.EntityId = input.EntityId;
        row.FieldName = input.FieldName;
        row.LangCode = input.LangCode;
        row.Content = Required(input.Content, settings.Number("localization.max_interface_text_length"));
        return row.Id == 0 ? Main.Add(row) : Main.Save(row, input.Version);
    }

    /// <summary>保存单条译文。</summary>
    public LangText SaveText(long? id, TranslationInput input) => Write(() =>
    {
        Validate(input.EntityName, input.EntityId, input.FieldName, input.LangCode);
        return Assign(id.HasValue ? Main.Get<LangText>(id.Value) : new LangText(), input);
    });

    private bool Remove(LangText row)
    {
        row.FieldName = "deleted-" + row.Id;
        Main.Remove(row);
        return true;
    }

    /// <summary>删除译文并失效缓存。</summary>
    public void DeleteText(long id) => Write(() => Remove(Main.Get<LangText>(id)));

    /// <summary>批量保存或清除字段译文。</summary>
    public List<LangText> Batch(TranslationBatch input) => Write(() =>
    {
        if (input.Translations.Length == 0 || input.Translations.Any(t => t == null || string.IsNullOrWhiteSpace(t.LangCode)))
            throw new Fault(ErrorCodes.TranslationInvalid);
        HashSet<string> seen = [];
        List<LangText> result = [];
        foreach (var item in input.Translations)
        {
            if (!seen.Add(item.LangCode)) throw new Fault(ErrorCodes.TranslationDuplicate);
            Validate(input.EntityName, input.EntityId, input.FieldName, item.LangCode);
            var row = Main.Rows<LangText>().First(t => t.EntityName == input.EntityName && t.EntityId == input.EntityId &&
                t.FieldName == input.FieldName && t.LangCode == item.LangCode);
            if (string.IsNullOrWhiteSpace(item.Content))
            {
                if (row != null) Remove(row);
                continue;
            }
            result.Add(Assign(row ?? new LangText(), new(input.EntityName, input.EntityId, input.FieldName, item.LangCode, item.Content)));
        }
        return result;
    });
    /// <summary>按企业选择可用语种；没有可用交集时回退本租户默认。</summary>
    public ActiveLanguage[] Available(Tenant? tenant)
    {
        var active = translations.Active();
        if (tenant?.LanguageCodes is not { Length: > 0 } codes) return active;
        var selected = active.Where(l => codes.Contains(l.Code)).ToArray();
        if (selected.Length == 0) return active.Where(l => l.IsDefault).ToArray();
        if (!selected.Any(l => l.IsDefault)) selected[0] = selected[0] with { IsDefault = true };
        return selected;
    }
    /// <summary>只保存当前企业的语种集合。</summary>
    public LanguageSet Configure(Tenant tenant, LanguageSet input) => Write(() =>
    {
        if (tenant.IsPlatform) throw Fault.Denied();
        if (input.Codes.Any(c => !translations.Active().Any(l => l.Code == c))) throw new Fault(ErrorCodes.LanguageInvalid);
        tenant.LanguageCodes = input.Codes.Distinct().ToArray();
        // 共享库沿用语种写事务，避免同一 SQLite 文件出现两个写连接。
        (tenant.TenantType == 2 ? db.Main : Main).Save(tenant, tenant.Version);
        return new LanguageSet(tenant.LanguageCodes);
    });
    private Language ByCode(string code) => Main.Rows<Language>().First(l => l.Code == code) ?? throw Fault.Missing();
    private static LanguageBundle Bundle(Language lang, InterfacePack? pack, bool draft) =>
        new(lang.Code, JsonSerializer.Deserialize<Dictionary<string, string>>((draft ? pack?.Draft : pack?.Published) ?? "{}")!,
            draft ? pack?.Version ?? 0 : lang.PublishedVersion, lang.PublishedVersion);
    /// <summary>读取当前快照，不向公共端返回草稿。</summary>
    public LanguageBundle Read(string code, bool draft)
    {
        var lang = ByCode(code);
        if (!draft && !lang.Active) throw Fault.Missing();
        var query = Main.Rows<InterfacePack>().Where(p => p.LanguageId == lang.Id);
        var pack = draft
            ? query.Select(p => new InterfacePack { Version = p.Version, Draft = p.Draft }).First()
            : query.Select(p => new InterfacePack { Published = p.Published }).First();
        return Bundle(lang, pack, draft);
    }
    /// <summary>锁定语种后保存草稿或发布。</summary>
    public LanguageBundle Change(string code, int version, Dictionary<string, string?>? changes) => Write(() =>
    {
        var lang = ByCode(code);
        var pack = Main.Rows<InterfacePack>().First(p => p.LanguageId == lang.Id) ?? new InterfacePack { LanguageId = lang.Id };
        if (pack.Version != version) throw Fault.Conflict();
        if (changes == null)
        {
            if (pack.Id == 0) throw Fault.Missing();
            pack.Published = pack.Draft;
            lang.PublishedVersion++;
            Main.Save(lang, lang.Version);
        }
        else
        {
            var texts = Bundle(lang, pack, true).Texts;
            foreach (var (key, text) in changes)
            {
                if (!Regex.IsMatch(key, @"^[a-zA-Z][a-zA-Z0-9_.-]{0,159}\z") ||
                    key.Split('.').Any(k => k is "__proto__" or "constructor" or "prototype" or ""))
                    throw new Fault(ErrorCodes.TranslationInvalid);
                if (string.IsNullOrWhiteSpace(text)) texts.Remove(key);
                else texts[key] = Required(text, settings.Number("localization.max_interface_text_length"));
            }
            pack.Draft = JsonSerializer.Serialize(texts);
        }
        if (pack.Id == 0) { pack.Version = 1; Main.Add(pack); }
        else Main.Save(pack, version);
        return Bundle(lang, pack, true);
    });
}
