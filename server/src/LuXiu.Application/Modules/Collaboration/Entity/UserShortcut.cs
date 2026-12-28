namespace LuXiu.Application;

/// <summary>用户工作台的快捷菜单设置。</summary>
[SugarTable("sys_user_shortcut")]
[SugarIndex("uq_user_shortcut_tenant_user", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class UserShortcut : EntityBaseTenant
{
    /// <summary>用户标识。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>按展示顺序排列的菜单编码。</summary>
    [SugarColumn(ColumnName = "menu_codes", ColumnDataType = "text")]
    public string MenuCodes { get; set; } = "";
}
