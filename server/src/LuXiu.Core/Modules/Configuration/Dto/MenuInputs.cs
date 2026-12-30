using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>菜单节点和关联权限配置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="SuperAdminOnly">是否仅超管可见。</param>
/// <param name="MenuType">菜单节点类型。</param>
/// <param name="Title">标题。</param>
/// <param name="ParentId">上级节点标识。</param>
/// <param name="TitleKey">标题的本地化键。</param>
/// <param name="Icon">菜单图标。</param>
/// <param name="RoutePath">前端路由路径。</param>
/// <param name="Component">前端组件路径。</param>
/// <param name="PermissionCode">关联权限码。</param>
/// <param name="SortNo">排序号。</param>
/// <param name="Visible">是否显示。</param>
/// <param name="KeepAlive">是否缓存页面状态。</param>
/// <param name="AffixTab">是否固定页签。</param>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="Url">HTTPS 外链。</param>
/// <param name="OpenMode">打开方式。</param>
/// <param name="ReportId">报表标识。</param>
public record MenuInput(string Code, [Required] bool? SuperAdminOnly, string MenuType, string Title, [Required] long? ParentId = null, string? TitleKey = null,
    string? Icon = null, string? RoutePath = null, string? Component = null, string? PermissionCode = null,
    [Required] int? SortNo = null, [Required] bool? Visible = null, [Required] int? Status = null, int? Version = null,
    string? Url = null, string? OpenMode = null, long? ReportId = null,
    [Required] bool? KeepAlive = null, [Required] bool? AffixTab = null);

/// <summary>已授权可用报表。</summary>
public interface IMenuReports
{
    /// <summary>当前租户可用的报表编号。</summary>
    HashSet<long> AvailableReports();
}
