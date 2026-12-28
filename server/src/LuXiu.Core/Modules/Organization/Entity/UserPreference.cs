namespace LuXiu.Core;

/// <summary>租户内个人界面偏好。</summary>
[SugarTable("sys_user_preference")]
[SugarIndex("uq_user_preference", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class UserPreference : EntityBaseTenant
{
    /// <summary>当前账号。</summary>
    [SugarColumn(ColumnName = "user_id")] public long UserId { get; set; }
    /// <summary>主题色。</summary>
    [SugarColumn(ColumnName = "theme", Length = 32)] public string Theme { get; set; } = "";
    /// <summary>明暗模式。</summary>
    [SugarColumn(ColumnName = "mode", Length = 16)] public string Mode { get; set; } = "";
    /// <summary>侧栏是否折叠。</summary>
    [SugarColumn(ColumnName = "sidebar_collapsed")] public bool SidebarCollapsed { get; set; }
    /// <summary>下次登录时使用的语种。</summary>
    [SugarColumn(ColumnName = "language", Length = 32)] public string Language { get; set; } = "";
    /// <summary>导航布局。</summary>
    [SugarColumn(ColumnName = "layout_mode", Length = 16, IsNullable = true)] public string? LayoutMode { get; set; }
    /// <summary>浅色主题下独立深色侧栏。</summary>
    [SugarColumn(ColumnName = "dark_sidebar", IsNullable = true)] public bool? DarkSidebar { get; set; }
    /// <summary>页签风格。</summary>
    [SugarColumn(ColumnName = "tab_style", Length = 16, IsNullable = true)] public string? TabStyle { get; set; }
    /// <summary>内容区宽度。</summary>
    [SugarColumn(ColumnName = "content_width", Length = 16, IsNullable = true)] public string? ContentWidth { get; set; }
    /// <summary>表格默认密度。</summary>
    [SugarColumn(ColumnName = "table_density", Length = 16, IsNullable = true)] public string? TableDensity { get; set; }
    /// <summary>扩展设置对象。</summary>
    [SugarColumn(ColumnName = "extra_json", Length = 2000)] public string ExtraJson { get; set; } = "{}";
}
