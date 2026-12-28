/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class DictController
{
    /// <summary>开放接口，字典列表。</summary>
    [HttpGet("/api/v1/open/dict-types"), OpenScope("tenant.dictionary.list")]
    public Result<Page<DictType>> OpenTenantDictionaryList([FromQuery] Query query)
        => Types(query);

    /// <summary>开放接口，字典详情。</summary>
    [HttpGet("/api/v1/open/dict-types/{typeId:long}"), OpenScope("tenant.dictionary.detail")]
    public Result<DictType> OpenTenantDictionaryDetail(long typeId)
        => TypeDetail(typeId);

    /// <summary>开放接口，新建字典。</summary>
    [HttpPost("/api/v1/open/dict-types"), OpenScope("tenant.dictionary.create")]
    public Result<DictType> OpenTenantDictionaryCreate(TypeInput input)
        => AddType(input);

    /// <summary>开放接口，编辑字典。</summary>
    [HttpPatch("/api/v1/open/dict-types/{typeId:long}"), OpenScope("tenant.dictionary.update")]
    public Result<DictType> OpenTenantDictionaryUpdate(long typeId, TypeInput input)
        => UpdateType(typeId, input);

    /// <summary>开放接口，删除字典。</summary>
    [HttpDelete("/api/v1/open/dict-types/{typeId:long}"), OpenScope("tenant.dictionary.delete")]
    public Result<bool> OpenTenantDictionaryDelete(long typeId)
        => DeleteType(typeId);

    /// <summary>开放接口，字典项列表。</summary>
    [HttpGet("/api/v1/open/dict-types/{typeId:long}/items"), OpenScope("tenant.dictionary.item.list")]
    public Result<Page<DictItem>> OpenTenantDictionaryItemList(long typeId, [FromQuery] Query query, string? ownerScope)
        => Items(typeId, query, ownerScope);

    /// <summary>开放接口，新建字典项。</summary>
    [HttpPost("/api/v1/open/dict-types/{typeId:long}/items"), OpenScope("tenant.dictionary.item.create")]
    public Result<DictItem> OpenTenantDictionaryItemCreate(long typeId, ItemInput input)
        => AddItem(input with { DictTypeId = typeId });

    /// <summary>开放接口，编辑字典项。</summary>
    [HttpPatch("/api/v1/open/dict-types/{typeId:long}/items/{id:long}"), OpenScope("tenant.dictionary.item.update")]
    public Result<DictItem> OpenTenantDictionaryItemUpdate(long typeId, long id, ItemInput input)
        { if (Item(id).Data.DictTypeId != typeId) throw Fault.Missing(); return UpdateItem(id, input with { DictTypeId = typeId }); }

    /// <summary>开放接口，删除字典项。</summary>
    [HttpDelete("/api/v1/open/dict-types/{typeId:long}/items/{id:long}"), OpenScope("tenant.dictionary.item.delete")]
    public Result<bool> OpenTenantDictionaryItemDelete(long typeId, long id)
        { if (Item(id).Data.DictTypeId != typeId) throw Fault.Missing(); return DeleteItem(id); }

    /// <summary>开放接口，字典选项。</summary>
    [HttpGet("/api/v1/open/dicts/all"), OpenScope("dicts.read")]
    public Result<Dictionary<string, DictItem[]>> OpenDictsRead([FromQuery] string[]? codes)
        => All(codes);
}
