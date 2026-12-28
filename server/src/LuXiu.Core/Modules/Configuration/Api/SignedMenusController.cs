/// <summary>已验签的应用入口，复用同域操作与校验。</summary>
public sealed partial class MenusController
{
    /// <summary>开放接口，应用菜单。</summary>
    [HttpGet("/api/v1/open/menus"), OpenScope("menus.read")]
    public Result<List<Menu>> OpenMenusRead()
        => Mine();
}
