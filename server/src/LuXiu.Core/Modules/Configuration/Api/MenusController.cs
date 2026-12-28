/// <summary>菜单与权限接口。</summary>
[Route("api/v1/menus")]
public sealed partial class MenusController(Database db, Access access, Translations translations, IMenuReports reports) : Api
{
    private const string Manage = "menus.manage";
    private readonly Menus menus = new(db, access, reports);

    /// <summary>获取当前用户本地化导航树。</summary>
    [HttpGet("my")]
    public Result<List<Menu>> Mine() => Send(translations.Menus(menus.Tree(false), RequestLanguage.Resolve(Request)));

    /// <summary>查询角色可分配的菜单树。</summary>
    [HttpGet("/api/v1/roles/grantable-menus"), RequirePermission("role.view", "role.manage")]
    public Result<List<Menu>> Grantable() => Send(translations.Menus(menus.Tree(true), RequestLanguage.Resolve(Request)));

    /// <summary>分页查询菜单定义。</summary>
    [HttpGet, RequirePermission(Manage)]
    public Result<Page<Menu>> List([FromQuery] Query q, string? scope)
    {
        var text = q.Text;
        var page = q.Read(access.Current.Rows<Menu>().Where(m => !m.Revoked).WhereIF(q.Status != null, m => m.Status == q.Status)
            .WhereIF(!string.IsNullOrWhiteSpace(scope), m => m.Scope == scope)
            .WhereIF(text != "", m => m.Code.Contains(text) || m.Title.Contains(text)), "sortNo");
        translations.Menus(page.Items, RequestLanguage.Resolve(Request));
        return Send(page);
    }
    /// <summary>读取菜单原始定义。</summary>
    [HttpGet("{id:long}"), RequirePermission(Manage)]
    public Result<Menu> Get(long id) => Send(access.Current.Get<Menu>(id));

    /// <summary>新增菜单或权限节点。</summary>
    [HttpPost, RequirePermission(Manage)]
    public Result<Menu> Create(MenuInput input) => Send(menus.Save(null, input));

    /// <summary>修改菜单或权限节点。</summary>
    [HttpPut("{id:long}"), RequirePermission(Manage)]
    public Result<Menu> Update(long id, MenuInput input) => Send(menus.Save(id, input));

    /// <summary>删除可移除的菜单节点。</summary>
    [HttpDelete("{id:long}"), RequirePermission(Manage)]
    public Result<bool> Delete(long id)
    {
        var item = access.Current.Get<Menu>(id);
        if (item.BuiltIn) throw new Fault(ErrorCodes.MenuProtected);
        if (access.Current.Rows<Menu>().Any(m => m.ParentId == id)) throw new Fault(ErrorCodes.MenuHasChildren);
        menus.EnsureUnused(id);
        item.Code = "#retired-" + id;
        access.Current.Remove(item);
        return Done();
    }
}
