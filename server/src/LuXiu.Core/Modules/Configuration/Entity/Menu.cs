namespace LuXiu.Core;

/// <summary>统一菜单树中的导航或权限节点。</summary>
[SugarTable("sys_menu")]
[SugarIndex("uq_sys_menu_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Menu : EntityBaseTenant
{
    /// <summary>套餐已撤销，保留租户自己的显示设置。</summary>
    [SugarColumn(ColumnName = "revoked")]
    public bool Revoked { get; set; }
    /// <summary>是否命中动态译文或租户自定义标题。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasCustomTranslation { get; set; }
    /// <summary>下级节点。</summary>
    [SugarColumn(IsIgnore = true)] public List<Menu> Children { get; set; } = [];
    /// <summary>上级节点标识。</summary>
    [SugarColumn(ColumnName = "parent_id")]
    public long ParentId { get; set; }
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>菜单作用域，取值为PLATFORM或COMMON。</summary>
    [SugarColumn(ColumnName = "scope", Length = 16)]
    public string Scope { get; set; } = "";
    /// <summary>菜单节点类型。</summary>
    [SugarColumn(ColumnName = "menu_type", Length = 16)]
    public string MenuType { get; set; } = "";
    /// <summary>标题。</summary>
    [SugarColumn(ColumnName = "title", Length = 100)]
    public string Title { get; set; } = "";
    /// <summary>标题的本地化键。</summary>
    [SugarColumn(ColumnName = "title_key", Length = 160)]
    public string TitleKey { get; set; } = "";
    /// <summary>菜单图标。</summary>
    [SugarColumn(ColumnName = "icon", Length = 64)]
    public string Icon { get; set; } = "";
    /// <summary>前端路由路径。</summary>
    [SugarColumn(ColumnName = "route_path", Length = 200)]
    public string RoutePath { get; set; } = "";
    /// <summary>前端组件路径。</summary>
    [SugarColumn(ColumnName = "component", Length = 200)]
    public string Component { get; set; } = "";
    /// <summary>关联权限码。</summary>
    [SugarColumn(ColumnName = "permission_code", Length = 100)]
    public string PermissionCode { get; set; } = "";
    /// <summary>排序号。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>是否显示。</summary>
    [SugarColumn(ColumnName = "visible")]
    public bool Visible { get; set; }
    /// <summary>切换页签时是否缓存页面状态。</summary>
    [SugarColumn(ColumnName = "keep_alive")]
    public bool KeepAlive { get; set; }
    /// <summary>是否固定为常驻页签。</summary>
    [SugarColumn(ColumnName = "affix_tab")]
    public bool AffixTab { get; set; }
    /// <summary>是否为内置记录。</summary>
    [SugarColumn(ColumnName = "built_in")]
    public bool BuiltIn { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>目标地址</summary>
    [SugarColumn(ColumnName = "url", IsNullable = true)]
    public string? Url { get; set; }
    /// <summary>打开方式</summary>
    [SugarColumn(ColumnName = "open_mode", IsNullable = true)]
    public string? OpenMode { get; set; }
    /// <summary>报表</summary>
    [SugarColumn(ColumnName = "report_id", IsNullable = true)]
    public long? ReportId { get; set; }
}
