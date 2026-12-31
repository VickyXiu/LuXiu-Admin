namespace LuXiu.Core;

/// <summary>个人界面偏好，更新时省略字段保留原值。</summary>
public record PreferenceInput(string? Theme = null, string? Mode = null, bool? SidebarCollapsed = null,
    string? Language = null, string? ExtraJson = null)
{
    // 工作台字段省略时保留，显式传 null 时清空。
    /// <summary>导航布局，可选 SIDE、TOP、MIX。</summary>
    public string? LayoutMode { get; init { field = value; LayoutModeSpecified = true; } }
    internal bool LayoutModeSpecified { get; private init; }
    /// <summary>浅色主题下独立深色侧栏。</summary>
    public bool? DarkSidebar { get; init { field = value; DarkSidebarSpecified = true; } }
    internal bool DarkSidebarSpecified { get; private init; }
    /// <summary>页签风格，可选 CARD、CHROME、PLAIN。</summary>
    public string? TabStyle { get; init { field = value; TabStyleSpecified = true; } }
    internal bool TabStyleSpecified { get; private init; }
    /// <summary>内容区宽度，可选 FLUID、FIXED。</summary>
    public string? ContentWidth { get; init { field = value; ContentWidthSpecified = true; } }
    internal bool ContentWidthSpecified { get; private init; }
    /// <summary>表格默认密度，可选 COMPACT、DEFAULT、RELAXED。</summary>
    public string? TableDensity { get; init { field = value; TableDensitySpecified = true; } }
    internal bool TableDensitySpecified { get; private init; }
}
