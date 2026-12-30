/// <summary>两级字典接口。</summary>
[Route("api/v1")]
public sealed partial class DictController(DictionaryService service) : Api
{
    private const string View = "dict.view", Manage = "dict.manage";

    /// <summary>获取当前租户合并后的可用字典。</summary>
    [HttpGet("dicts/all")]
    public Result<Dictionary<string, DictItem[]>> All([FromQuery] string[]? codes) =>
        Send(service.Localized(RequestLanguage.Resolve(Request), codes));

    /// <summary>分页查询可见字典类型。</summary>
    [HttpGet("dict-types"), RequirePermission(View, Manage)]
    public Result<Page<DictType>> Types([FromQuery] Query q) => Send(service.TypePage(q, RequestLanguage.Resolve(Request)));

    /// <summary>查看字典类型原始信息。</summary>
    [HttpGet("dict-types/{id:long}"), RequirePermission(View, Manage)]
    public Result<DictType> TypeDetail(long id) => Send(service.Type(id));
    /// <summary>新建字典类型。</summary>
    [HttpPost("dict-types"), RequirePermission(Manage)]
    public Result<DictType> AddType(TypeInput input) => Send(service.SaveType(null, input));
    /// <summary>编辑字典类型。</summary>
    [HttpPut("dict-types/{id:long}"), RequirePermission(Manage)]
    public Result<DictType> UpdateType(long id, TypeInput input) => Send(service.SaveType(id, input));
    /// <summary>删除未受保护的字典类型。</summary>
    [HttpDelete("dict-types/{id:long}"), RequirePermission(Manage)]
    public Result<bool> DeleteType(long id)
    {
        service.DeleteType(id);
        return Done();
    }

    /// <summary>分页查询指定类型的字典项。</summary>
    [HttpGet("dict-items"), RequirePermission(View, Manage)]
    public Result<Page<DictItem>> Items(long dictTypeId, [FromQuery] Query q, string? ownerScope)
    {
        return Send(service.List(dictTypeId, q, ownerScope, RequestLanguage.Resolve(Request)));
    }
    /// <summary>读取字典项原始信息。</summary>
    [HttpGet("dict-items/{id:long}"), RequirePermission(View, Manage)]
    public Result<DictItem> Item(long id) => Send(service.Get(id));
    /// <summary>新增公共或租户字典项。</summary>
    [HttpPost("dict-items"), RequirePermission(Manage)]
    public Result<DictItem> AddItem(ItemInput input) => Send(service.Save(null, input));
    /// <summary>修改指定归属的字典项。</summary>
    [HttpPut("dict-items/{id:long}"), RequirePermission(Manage)]
    public Result<DictItem> UpdateItem(long id, ItemInput input) => Send(service.Save(id, input));
    /// <summary>删除可维护的字典项。</summary>
    [HttpDelete("dict-items/{id:long}"), RequirePermission(Manage)]
    public Result<bool> DeleteItem(long id)
    {
        service.Delete(id);
        return Done();
    }

    /// <summary>恢复字典项全局值。</summary>
    [HttpPost("dict-items/{id:long}/reset"), RequirePermission(Manage)]
    public Result<DictItem> ResetItem(long id) => Send(service.Reset(id));
}
