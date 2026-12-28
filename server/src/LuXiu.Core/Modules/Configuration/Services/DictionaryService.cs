using Microsoft.Extensions.Caching.Memory;

namespace LuXiu.Core;

/// <summary>当前租户字典管理。</summary>
public sealed class DictionaryService(Database db, Access access, IMemoryCache cache, IDictionaryRevision revision, IEventPublisher events, IConfiguration cfg, IEnumerable<IDictionaryReferences> references, Translations translations)
{
    private Store Main => db.Context;
    private Store Local => access.Current;
    private bool Platform => access.Platform;

    /// <summary>分页查询字典类型。</summary>
    public ISugarQueryable<DictType> Types() => Main.Rows<DictType>();
    /// <summary>获取指定字典类型。</summary>
    public DictType Type(long id) => Types().First(t => t.Id == id) ?? throw Fault.Missing();


    /// <summary>保存类型并失效缓存。</summary>
    public DictType SaveType(long? id, TypeInput input)
    {
        access.Require("dict.manage");
        var type = id == null ? new DictType { TenantId = Local.TenantId } : Type(id.Value);
        DictionaryRules.CheckType(type, input);
        // 公共类型可在新建或编辑时启用保护，启用后不可降级。
        if (access.Platform && type.SysFlag != "Y") type.SysFlag = Flag(Required(input.SysFlag));
        type.Code = Key(input.Code);
        if (type.IsEnum) throw new Fault(ErrorCodes.DictEnumReadOnly);
        type.Name = Required(input.Name, 100);
        type.IsTenant = access.Platform ? Flag(Required(input.IsTenant)) : "Y";
        type.OrderNo = Present(input.OrderNo);
        type.Remark = Optional(input.Remark, 500);
        type.Status = Status(input.Status);
        return Main.Atomic(() =>
        {
            if (Main.Rows<DictType>().Any(t => t.Id != type.Id && t.Code == type.Code)) throw Fault.Duplicate();
            var result = id == null ? Main.Add(type) : Main.Save(type, input.Version);
            events.Publish(Main, new CacheInvalidated());
            return result;
        });
    }

    /// <summary>删除可移除类型。</summary>
    public void DeleteType(long id)
    {
        access.Require("dict.manage");
        var type = Type(id);
        if (type.SysFlag == "Y") throw new Fault(ErrorCodes.DictTypeProtected);
        if (Main.Rows<DictItem>().Any(i => i.DictTypeId == id)) throw new Fault(ErrorCodes.DictTypeInUse);
        type.Code = "deleted-" + type.Id;
        Remove(Main, type);
    }

    private static DictItem Decorate(DictItem item, DictType type)
    {
        item.TypeCode = type.Code;
        item.IsTenant = type.IsTenant;
        item.SysFlag = type.SysFlag;
        return item;
    }

    private IEnumerable<DictItem> Items(long? typeId)
    {
        return Main.Rows<DictItem>().WhereIF(typeId.HasValue, x => x.DictTypeId == typeId).ToList();
    }

    /// <summary>合并可见的公共与租户字典项。</summary>
    public Dictionary<string, DictItem[]> All(bool english) => Catalog(english, false);

    internal readonly record struct CatalogKey(long TenantId, bool English, bool IncludeDisabled, long Revision);

    private Dictionary<string, DictItem[]> Catalog(bool english, bool includeDisabled)
    {
        var key = new CatalogKey(Local.TenantId, english, includeDisabled, revision.Read(Local.Owner));
        return cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(cfg.Number("Redis:DictionaryCacheSeconds"));
            var options = Items(null).Where(i => includeDisabled || i.Status == 1).ToLookup(i => i.DictTypeId);
            var groups = Types().WhereIF(!includeDisabled, t => t.Status == 1).ToList();
            return groups.ToDictionary(type => type.Code, type =>
            {
                var values = options[type.Id].OrderBy(i => i.OrderNo).ThenBy(i => i.Id).ToArray();
                foreach (var item in values)
                {
                    Decorate(item, type);
                    if (english) item.Label = BuiltInLabels.Option(item);
                }
                return values;
            });
        })!;
    }

    /// <summary>在选项副本上批量应用当前租户译文，不修改共享缓存。</summary>
    public Dictionary<string, DictItem[]> Localized(string language, string[]? codes, bool includeDisabled = false)
    {
        var copy = Catalog(RequestLanguage.IsEnglish(language), includeDisabled)
            .Where(g => codes is not { Length: > 0 } || codes.Contains(g.Key))
            .ToDictionary(g => g.Key, g => g.Value.Select(i => i.Copy()).ToArray());
        translations.Items(copy.Values.SelectMany(items => items), language);
        return copy;
    }

    /// <summary>分页读取字典项。</summary>
    public Page<DictItem> List(long typeId, Query q, string? owner, string language)
    {
        var type = Type(typeId);
        var filtered = Items(typeId).Where(i => (string.IsNullOrEmpty(owner) || owner == i.OwnerScope) &&
            (q.Status == null || i.Status == q.Status) &&
            (i.Label.Contains(q.Text) || i.Value.Contains(q.Text) || i.Code.Contains(q.Text)));
        var page = q.Memory(filtered.Select(i => Decorate(i, type)), "orderNo");
        translations.Items(page.Items, language);
        return page;
    }

    /// <summary>按归属读取字典项。</summary>
    public DictItem Get(long id)
    {
        var item = Main.Get<DictItem>(id);
        return Decorate(item, Type(item.DictTypeId));
    }

    private void Writable(DictType type, string? owner) =>
        DictionaryRules.Writable(type, owner, Platform, access.Permissions.Contains("dict.manage"));

    /// <summary>校验归属并保存字典项。</summary>
    public DictItem Save(long? id, ItemInput input)
    {
        var item = id.HasValue ? Get(id.Value) : null;
        var type = Type(input.DictTypeId);
        Writable(type, input.OwnerScope);
        if (item != null && (item.DictTypeId != type.Id || item.OwnerScope != input.OwnerScope))
            throw new Fault(ErrorCodes.DictOwnerImmutable);
        item ??= new DictItem();
        item.DictTypeId = type.Id;
        var value = Required(input.Value, 128);
        if (item.Id != 0 && (item.Value != value || input.Status != 1)) EnsureUnused(item, type, item.Value == value);
        item.Value = value;
        item.Label = Required(input.Label, 128);
        item.Code = Optional(input.Code, 64);
        item.ExtData = Optional(input.ExtData, 4096);
        if (item.ExtData != "")
        {
            try { using var json = JsonDocument.Parse(item.ExtData); }
            catch (JsonException) { throw new Fault(ErrorCodes.DictExtDataInvalid); }
        }
        item.StyleSetting = Optional(input.StyleSetting, 500);
        item.ClassSetting = Optional(input.ClassSetting, 128);
        item.TagType = Optional(input.TagType, 32);
        item.Status = Status(input.Status);
        item.OrderNo = Present(input.OrderNo);
        item.IsDefault = Present(input.IsDefault) && item.Status == 1;
        item.Remark = Optional(input.Remark, 500);
        Write(Main, item, input.Version);
        return Decorate(item, type);
    }

    private void Write(Store store, DictItem item, int? version) =>
        store.Atomic(() =>
        {
            store.Db.Updateable<DictType>().SetColumns(x => x.Version == x.Version).Where(x => x.Id == item.DictTypeId).ExecuteCommand();
            if (item.Code.Length != 0)
            {
                if (Items(item.DictTypeId).Any(x => x.Id != item.Id && string.Equals(item.Code, x.Code, StringComparison.OrdinalIgnoreCase))) throw Fault.Duplicate();
            }
            if (item.IsDefault)
            {
                foreach (var other in store.Rows<DictItem>().Where(x => x.DictTypeId == item.DictTypeId &&
                    x.IsDefault && x.Id != item.Id).ToList())
                {
                    other.IsDefault = false;
                    store.Save(other, other.Version);
                }
            }
            var saved = item.Id == 0 ? store.Add(item) : store.Save(item, version);
            events.Publish(store, new CacheInvalidated());
            return saved;
        });

    private void EnsureUnused(DictItem item, DictType type, bool disabling = false)
    {
        if (type.Code is not ("org_type" or "employee_status" or "employment_type" or "notice_type" or "notice_priority")) return;
        if (Dictionaries.Groups.Any(g => g.Code == type.Code && g.Options.Any(o => o.Value == item.Value)))
            throw new Fault(ErrorCodes.DictItemProtected);
        var value = item.Value;
        Store[] stores = [Local];
        foreach (var store in stores)
        {
            bool used = type.Code switch
            {
                "org_type" => store.Rows<Organization>().Any(o => o.OrgType == value),
                "employee_status" => store.Rows<User>().Any(u => u.EmployeeStatus == value),
                "employment_type" => store.Rows<User>().Any(u => u.EmploymentType == value),
                _ => references.Any(r => r.InUse(store, type.Code, value))
            };
            if (used && (!disabling || Parameters.Resolve(Main, cfg, store, "dict.allow_disable_referenced") != "1")) throw new Fault(ErrorCodes.DictItemInUse);
        }
    }

    /// <summary>删除允许维护的字典项。</summary>
    public void Delete(long id)
    {
        var item = Get(id);
        var type = Type(item.DictTypeId);
        Writable(type, item.OwnerScope);
        EnsureUnused(item, type);
        item.Value = "deleted-" + item.Id;
        Remove(Main, item);
    }

    private void Remove<T>(Store store, T row) where T : EntityBase, new() => store.Atomic(() =>
    {
        store.Remove(row);
        events.Publish(store, new CacheInvalidated());
        return true;
    });
}
