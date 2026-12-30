using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>语种与字段译文维护。</summary>
public sealed partial class LanguageService(Database db, Translations translations, RuntimeSettings settings, IDistributedLock locks, Access access)
{
    private Store Main => db.Context;

    internal List<Language> Catalog() => translations.Catalog();

    // 零拷贝企业没有可用作行锁的内置语种，按域串行校验、写入和提交。
    private T Write<T>(Func<T> work)
    {
        using var lease = locks.TryAcquire($"languages:{Main.Owner}") ?? throw Fault.Conflict();
        var result = Main.Atomic(() =>
        {
            var updated = work();
            lease.Lost.ThrowIfCancellationRequested();
            return updated;
        });
        translations.ResetRequest();
        return result;
    }

    /// <summary>保存语种设置。</summary>
    public Language Save(long? id, LanguageInput input) => Write(() =>
    {
        var row = id.HasValue ? Main.Setting<Language>(id.Value) : new Language();
        var code = Required(input.Code, 32);
        if (!Regex.IsMatch(code, @"^[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*\z") ||
            input.Direction is not ("LTR" or "RTL") || Present(input.WeekStart) is < 0 or > 6)
            throw new Fault(ErrorCodes.LanguageInvalid);
        if (id.HasValue && row.Code != code) throw new Fault(ErrorCodes.LanguageProtected);
        if (!id.HasValue && Main.Effective<Language>().Any(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
            throw Fault.Duplicate();
        if (row.Active && !Present(input.Active)) CheckActive();
        if (input.IsDefault == true && !Present(input.Active) || row.IsDefault && (!Present(input.Active) || input.IsDefault == false))
            throw new Fault(ErrorCodes.LanguageProtected);
        if (input.IsDefault == true && !row.IsDefault)
        {
            foreach (var other in Main.Effective<Language>().Where(l => l.IsDefault && l.TenantId == Main.Owner))
            {
                other.IsDefault = false;
                Main.SaveSetting(other, other.Version);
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
        Main.SaveSetting(row, input.Version);
        return row.IsOverridden ? Catalog().Single(l => l.Id == row.Id) : row;
    });

    private void CheckActive()
    {
        if (Main.Effective<Language>().Count(l => l.Active) <= 1) throw new Fault(ErrorCodes.LanguageLastActive);
    }

    /// <summary>删除非受保护语种。</summary>
    public void Delete(long id) => Write(() =>
    {
        var row = Main.Setting<Language>(id);
        if (row.BuiltIn || row.IsDefault || row.PublishedVersion > 0) throw new Fault(ErrorCodes.LanguageProtected);
        if (Main.Rows<InterfacePack>().Any(p => p.LanguageId == id) ||
            db.Workspace(Main.Owner).LanguageCodes?.Contains(row.Code) == true) throw new Fault(ErrorCodes.LanguageInUse);
        if (row.Active) CheckActive();
        if (Main.Rows<LangText>().Any(t => t.LangCode == row.Code)) throw new Fault(ErrorCodes.LanguageInUse);
        row.Code = "deleted-" + row.Id;
        Main.Remove(row);
        return true;
    });

    private void Validate(string entity, long id, string field, string lang)
    {
        TranslationKeys.Check(entity, id, field, lang);
        if (entity == "SysMenu" && !CanTranslateMenu(id)) throw Fault.Denied();
        if (Main.Effective<Language>(l => l.Code == lang).SingleOrDefault()?.Code != lang)
            throw new Fault(ErrorCodes.TranslationInvalid);
    }

    private LangText Assign(LangText row, TranslationInput input)
    {
        row.EntityName = input.EntityName;
        row.EntityId = input.EntityId;
        row.FieldName = input.FieldName;
        row.LangCode = input.LangCode;
        row.Content = Required(input.Content, settings.Number("localization.max_interface_text_length"));
        return Main.SaveSetting(row, input.Version);
    }

    /// <summary>保存单条译文。</summary>
    public LangText SaveText(long? id, TranslationInput input) => Write(() =>
    {
        Validate(input.EntityName, input.EntityId, input.FieldName, input.LangCode);
        var row = id.HasValue ? Text(id.Value) :
            Main.Effective<LangText>(t => t.EntityName == input.EntityName && t.EntityId == input.EntityId &&
                t.FieldName == input.FieldName && t.LangCode == input.LangCode).SingleOrDefault() ?? new LangText();
        if (!id.HasValue && row.Id != 0 && row.TenantId == Main.Owner) throw Fault.Duplicate();
        if (row.Id != 0 && (row.IsOverridden || row.TenantId != Main.Owner) &&
            !row.SettingKey().Equals((input.EntityName, input.EntityId, input.FieldName, input.LangCode))) throw Fault.Denied();
        return Assign(row, input);
    });

    private bool Remove(LangText row)
    {
        if (row.IsOverridden) { Main.Reset(row); return true; }
        if (row.TenantId != Main.Owner) throw Fault.Denied();
        row.FieldName = "deleted-" + row.Id;
        Main.Remove(row);
        return true;
    }

    /// <summary>删除译文并失效缓存。</summary>
    public void DeleteText(long id) => Write(() => Remove(Text(id)));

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
            var row = Main.Effective<LangText>(t => t.EntityName == input.EntityName && t.EntityId == input.EntityId &&
                t.FieldName == input.FieldName && t.LangCode == item.LangCode).SingleOrDefault();
            if (string.IsNullOrWhiteSpace(item.Content))
            {
                if (row?.TenantId == Main.Owner) Remove(row);
                continue;
            }
            result.Add(Assign(row ?? new LangText(), new(input.EntityName, input.EntityId, input.FieldName, item.LangCode, item.Content)));
        }
        return result;
    });
    /// <summary>按企业选择可用语种；没有可用交集时回退本租户默认。</summary>
    public ActiveLanguage[] Available(IWorkspace? tenant)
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
        if (input.Codes.Any(c => !translations.Active().Any(l => l.Code == c))) throw new Fault(ErrorCodes.LanguageInvalid);
        tenant.LanguageCodes = input.Codes.Distinct().ToArray();
        // 共享库沿用语种写事务，避免同一 SQLite 文件出现两个写连接。
        (tenant.TenantType == 2 ? db.Main : Main).Save(tenant, tenant.Version);
        Main.Invalidate();
        return new LanguageSet(tenant.LanguageCodes);
    });
    private Language ByCode(string code) =>
        Main.Effective<Language>(l => l.Code == code).SingleOrDefault() ?? throw Fault.Missing();

    private (InterfacePack? Pack, string? Source, int Published) Context(Language lang)
    {
        var local = Main.Rows<InterfacePack>().First(p => p.LanguageId == lang.Id);
        if (Main.Owner == Store.System || !lang.BuiltIn) return (local, null, lang.PublishedVersion);
        var source = db.Main.Rows<InterfacePack>().Where(p => p.LanguageId == lang.Id).Select(p => p.Published).First() ?? "{}";
        var version = lang.IsOverridden ? db.Main.Get<Language>(lang.Id).PublishedVersion : lang.PublishedVersion;
        return (local, source, version + (local?.Publications ?? 0));
    }

    /// <summary>企业仅读取宿主发布内容，并分别叠加本域草稿或发布增量。</summary>
    public LanguageBundle Read(string code, bool draft)
    {
        var lang = ByCode(code);
        if (!draft && !lang.Active) throw Fault.Missing();
        var (pack, source, published) = Context(lang);
        var raw = draft ? pack?.Draft : pack?.Published;
        var version = draft ? pack?.Version ?? 0 : published;
        if (source == null || pack == null)
            return new(lang.Code, InterfaceDelta.Texts(source ?? raw ?? "{}"), version, published);

        // 单键恢复同时作用于草稿和发布版本。只合并请求的版本，另一版本仅贡献可恢复的键名。
        var current = InterfaceDelta.Parse(raw);
        var other = InterfaceDelta.Parse(draft ? pack.Published : pack.Draft);
        return new(lang.Code, current.Apply(source), version, published)
        {
            IsOverridden = !current.Empty,
            CanReset = true,
            OverriddenKeys = current.Keys.Union(other.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()
        };
    }

    /// <summary>保存界面文案草稿或独立发布当前草稿。</summary>
    public LanguageBundle Change(string code, int version, Dictionary<string, string?>? changes) => Write(() =>
    {
        var lang = ByCode(code);
        var (local, source, _) = Context(lang);
        var pack = local ?? new InterfacePack { LanguageId = lang.Id };
        if (pack.Version != version) throw Fault.Conflict();
        if (changes == null)
        {
            if (local == null) throw Fault.Missing();
            pack.Published = pack.Draft;
            pack.PublishedEdits = pack.DraftEdits;
            if (source != null) pack.Publications++;
            else
            {
                lang.PublishedVersion++;
                Main.Save(lang, lang.Version);
            }
        }
        else
        {
            var texts = source == null ? InterfaceDelta.Texts(pack.Draft) : InterfaceDelta.Parse(pack.Draft).Apply(source);
            foreach (var (key, text) in changes)
            {
                if (!Regex.IsMatch(key, @"^[a-zA-Z][a-zA-Z0-9_.-]{0,159}\z") ||
                    key.Split('.').Any(k => k is "__proto__" or "constructor" or "prototype" or ""))
                    throw new Fault(ErrorCodes.TranslationInvalid);
                if (string.IsNullOrWhiteSpace(text)) texts.Remove(key);
                else texts[key] = Required(text, settings.Number("localization.max_interface_text_length"));
            }
            if (source != null)
            {
                pack.Draft = InterfaceDelta.Between(source, texts).Encode();
                if (local == null) pack.Published = InterfaceDelta.Parse(null).Encode();
            }
            else if (lang.BuiltIn && InterfacePackSeed.Source(code) is string original)
            {
                var edits = InterfaceDelta.Between(original, texts);
                pack.DraftEdits = edits.Empty ? null : edits.Encode();
                pack.Draft = InterfaceDelta.Merge(original, pack.DraftEdits);
            }
            else pack.Draft = JsonSerializer.Serialize(texts);
        }
        if (local == null) { pack.Version = 1; Main.Add(pack); }
        else Main.Save(pack, version);
        return Read(code, true);
    });

    /// <summary>恢复一个键或整包的全局发布值，同时移除对应草稿与已发布覆盖。</summary>
    public LanguageBundle Restore(string code, string? key, int? version) => Write(() =>
    {
        var lang = ByCode(code);
        var (pack, source, _) = Context(lang);
        if (source == null) throw Fault.Denied();
        if (pack == null) return Read(code, true);
        if (version.HasValue && pack.Version != version) throw Fault.Conflict();
        var draft = InterfaceDelta.Parse(pack.Draft);
        var published = InterfaceDelta.Parse(pack.Published);
        if (key != null)
        {
            key = Required(key, 160);
            var draftChanged = draft.Restore(key);
            var publishedChanged = published.Restore(key);
            if (!draftChanged && !publishedChanged) return Read(code, true);
        }
        if (key == null || draft.Empty && published.Empty)
        {
            var owner = Main.Owner;
            if (Main.Db.Deleteable<InterfacePack>().Where(p => p.TenantId == owner && p.Id == pack.Id &&
                p.Version == pack.Version).ExecuteCommand() != 1) throw Fault.Conflict();
            Main.Invalidate();
        }
        else
        {
            if (published.Encode() != pack.Published) pack.Publications++;
            pack.Draft = draft.Encode();
            pack.Published = published.Encode();
            Main.Save(pack, pack.Version);
        }
        return Read(code, true);
    });

    /// <summary>恢复企业对语言目录的覆盖。</summary>
    public Language Reset(long id) => Write(() =>
    {
        var language = Main.Setting<Language>(id);
        Main.Reset(language);
        var catalog = Catalog();
        if (catalog.Count(l => l.Active && l.IsDefault) != 1) throw new Fault(ErrorCodes.LanguageProtected);
        return catalog.Single(l => l.Id == id);
    });

    internal Page<Language> List(Query query, bool? active)
    {
        var key = query.Text;
        return query.Memory(Catalog()
            .Where(l => (!active.HasValue || l.Active == active) && (key == "" || l.Name.Contains(key) || l.Code.Contains(key))), "id");
    }

    internal Language Detail(long id) => Catalog().SingleOrDefault(l => l.Id == id) ?? throw Fault.Missing();

    internal LanguageBundle Bundle(string code, IWorkspace tenant)
    {
        if (!Available(tenant).Any(l => l.Code == code)) throw Fault.Missing();
        return Read(code, false);
    }

    internal LanguageSet Selected() => new(access.Tenant.LanguageCodes ?? []);

    internal LanguageSet Set(LanguageSet input) => Configure(access.Tenant as Tenant ?? throw Fault.Denied(), input);
}
