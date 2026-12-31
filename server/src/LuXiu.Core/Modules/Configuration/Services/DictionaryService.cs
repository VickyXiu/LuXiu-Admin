namespace LuXiu.Core;

/// <summary>当前租户字典管理。</summary>
public sealed class DictionaryService(Database db, Access access, BusinessCache cache, IDictionaryRevision revision, IConfiguration cfg, IEnumerable<IDictionaryReferences> references, TranslationService translations, IDistributedLock locks)
{
    private Store Main => db.Context;
    private Store Local => access.Current;

    /// <summary>分页查询字典类型。</summary>
    public List<DictType> Types() => Main.Effective<DictType>();
    /// <summary>获取指定字典类型。</summary>
    public DictType Type(long id) => Types().FirstOrDefault(t => t.Id == id) ?? throw Fault.Missing();


    /// <summary>保存类型并失效缓存。</summary>
    public DictType SaveType(long? id, TypeInput input)
    {
        access.Require("dict.manage");
        var type = id == null ? new DictType { TenantId = Local.TenantId } : Type(id.Value);
        if (type.TenantId != Main.Owner) throw new Fault(ErrorCodes.DictTypeProtected);
        DictionaryRules.CheckType(type, input);
        // 公共类型可在新建或编辑时启用保护，启用后不可降级。
        if (access.IsSystem && type.SysFlag != "Y") type.SysFlag = Flag(Required(input.SysFlag));
        type.Code = Key(input.Code);
        if (type.IsEnum) throw new Fault(ErrorCodes.DictEnumReadOnly);
        type.Name = Required(input.Name, 100);
        type.IsTenant = access.IsSystem ? Flag(Required(input.IsTenant)) : "Y";
        type.OrderNo = Present(input.OrderNo);
        type.Remark = Optional(input.Remark, 500);
        type.Status = Status(input.Status);
        return Main.Atomic(() =>
        {
            if (Types().Any(t => t.Id != type.Id && t.Code == type.Code)) throw Fault.Duplicate();
            return id == null ? Main.Add(type) : Main.Save(type, input.Version);
        });
    }

    /// <summary>删除可移除类型。</summary>
    public void DeleteType(long id)
    {
        access.Require("dict.manage");
        var type = Type(id);
        if (type.TenantId != Main.Owner || type.SysFlag == "Y") throw new Fault(ErrorCodes.DictTypeProtected);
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
        return typeId.HasValue ? Main.Effective<DictItem>(x => x.DictTypeId == typeId) : Main.Effective<DictItem>();
    }

    /// <summary>合并可见的公共与租户字典项。</summary>
    public Dictionary<string, DictItem[]> All(bool english) => Catalog(english, false)
        .ToDictionary(g => g.Key, g => g.Value.Select(i => i.Copy()).ToArray());

    private sealed record CachedItem(DictItem Item, long? OverrideId)
    {
        internal DictItem Copy()
        {
            var copy = Item.Copy();
            copy.OverrideId = OverrideId;
            return copy;
        }
    }

    private Dictionary<string, CachedItem[]> Catalog(bool english, bool includeDisabled)
    {
        var key = cache.Key(Local.Owner, $"dict:{revision.Stamp(Local.Owner)}:{english}:{includeDisabled}");
        return cache.Read(key, cfg.Number("Redis:DictionaryCacheSeconds"), () =>
        {
            var options = Items(null).Where(i => includeDisabled || i.Status == 1).ToLookup(i => i.DictTypeId);
            var groups = Types().Where(t => includeDisabled || t.Status == 1).ToList();
            return groups.ToDictionary(type => type.Code, type =>
            {
                var values = options[type.Id].OrderBy(i => i.OrderNo).ThenBy(i => i.Id).ToArray();
                foreach (var item in values)
                {
                    Decorate(item, type);
                    if (english) item.Label = BuiltInLabels.Option(item);
                }
                return values.Select(v => new CachedItem(v, v.OverrideId)).ToArray();
            });
        });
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

    // 译文管理包含已停用的目标，只复制并翻译当前页所需的字典项。
    internal Dictionary<long, string> ItemLabels(string language, HashSet<long> ids)
    {
        var items = Catalog(false, true).Values.SelectMany(group => group)
            .Where(item => ids.Contains(item.Item.Id)).Select(item => item.Copy()).ToArray();
        translations.Items(items, language);
        return items.ToDictionary(item => item.Id, item => item.Label);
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
        var item = Main.Setting<DictItem>(id);
        return Decorate(item, Type(item.DictTypeId));
    }

    private void Writable(DictType type, string? owner) =>
        DictionaryRules.Writable(type, owner, access.IsSystem, access.Permissions.Contains("dict.manage"));

    /// <summary>校验归属并保存字典项。</summary>
    public DictItem Save(long? id, ItemInput input)
    {
        var item = id.HasValue ? Get(id.Value) : null;
        var type = Type(input.DictTypeId);
        Writable(type, input.OwnerScope);
        if (item != null && (item.DictTypeId != type.Id || item.TenantId == Main.Owner && item.OwnerScope != input.OwnerScope))
            throw new Fault(ErrorCodes.DictOwnerImmutable);
        if (item != null && (item.TenantId != Main.Owner || item.IsOverridden) && input.Value != item.Value)
            throw new Fault(ErrorCodes.DictItemProtected);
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
        Write(item, input.Version);
        return Decorate(item, type);
    }

    private void Write(DictItem item, int? version)
    {
        // 企业可直接覆写全局类型下的项，本库未必存在字典类型行可锁。
        using var lease = locks.TryAcquire($"dictionary:{Main.Owner}:{item.DictTypeId}") ?? throw Fault.Conflict();
        Main.Atomic(() =>
        {
            var others = Items(item.DictTypeId).Where(x => x.Id != item.Id).ToList();
            if (others.Any(x => x.Value == item.Value || item.Code.Length > 0 &&
                string.Equals(item.Code, x.Code, StringComparison.OrdinalIgnoreCase))) throw Fault.Duplicate();
            if (item.IsDefault)
            {
                foreach (var other in others.Where(x => x.IsDefault && x.TenantId == Main.Owner))
                {
                    other.IsDefault = false;
                    Main.SaveSetting(other, other.Version);
                }
            }
            var saved = Main.SaveSetting(item, version);
            lease.Lost.ThrowIfCancellationRequested();
            return saved;
        });
    }

    private void EnsureUnused(DictItem item, DictType type, bool disabling = false)
    {
        if (type.Code is not ("org_type" or "employee_status" or "employment_type" or "notice_type" or "notice_priority")) return;
        if (item.TenantId == Main.Owner && !item.IsOverridden && Dictionaries.Groups.Any(g => g.Code == type.Code && g.Options.Any(o => o.Value == item.Value)))
            throw new Fault(ErrorCodes.DictItemProtected);
        bool used = references.Any(r => r.InUse(Local, type.Code, item.Value));
        if (used && (!disabling || ParameterService.Resolve(Main, cfg, Local, "dict.allow_disable_referenced") != "1"))
            throw new Fault(ErrorCodes.DictItemInUse);
    }

    /// <summary>删除允许维护的字典项。</summary>
    public void Delete(long id)
    {
        var item = Get(id);
        var type = Type(item.DictTypeId);
        if (item.IsOverridden) { Reset(id); return; }
        Writable(type, item.OwnerScope);
        EnsureUnused(item, type);
        item.Value = "deleted-" + item.Id;
        Remove(Main, item);
    }

    /// <summary>删除企业覆盖项，恢复对应的全局字典项。</summary>
    public DictItem Reset(long id)
    {
        var item = Get(id);
        Writable(Type(item.DictTypeId), item.OwnerScope);
        Main.Reset(item);
        return Get(id);
    }

    private void Remove<T>(Store store, T row) where T : EntityBase, new() => store.Atomic(() =>
    {
        store.Remove(row);
        return true;
    });

    internal Page<DictType> TypePage(Query q, string language)
    {
        var key = q.Text;
        var page = q.Memory(Types().Where(t => (q.Status == null || t.Status == q.Status) &&
            (key == "" || t.Code.Contains(key) || t.Name.Contains(key))), "orderNo");
        translations.Types(page.Items, language);
        return page;
    }

    /// <summary>返回当前域已启用字典的本地化名称。</summary>
    public List<DictType> EnabledTypes(string language)
    {
        var types = Types().Where(t => t.Status == (int)CommonStatusEnum.Enabled).OrderBy(t => t.Code).ToList();
        translations.Types(types, language);
        return types;
    }

    /// <summary>按业务值核对已启用选项。未指定值时只读显式勾选的默认项。</summary>
    public static DictItem? EnabledOption(Store store, string code, string? value)
    {
        var type = store.Effective<DictType>(t => t.Code == code).SingleOrDefault(t => t.Status == 1);
        if (type == null) return null;
        return store.Effective<DictItem>(i => i.DictTypeId == type.Id)
            .FirstOrDefault(i => i.Status == 1 && (value == null ? i.IsDefault : i.Value == value));
    }
}
