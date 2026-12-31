namespace LuXiu.Core;

/// <summary>站点品牌资料。</summary>
public abstract class SiteBrand : EntityBase
{
    /// <summary>登录背景。</summary>
    [SugarColumn(ColumnName = "login_background", Length = 512, IsNullable = true)]
    public string? LoginBackground { get; set; }
    /// <summary>租户标志地址。</summary>
    [SugarColumn(ColumnName = "logo", Length = 500)]
    public string Logo { get; set; } = "";
    /// <summary>标题。</summary>
    [SugarColumn(ColumnName = "title", Length = 120)]
    public string Title { get; set; } = "";
    /// <summary>副标题。</summary>
    [SugarColumn(ColumnName = "vice_title", Length = 180)]
    public string ViceTitle { get; set; } = "";
    /// <summary>水印文本。</summary>
    [SugarColumn(ColumnName = "watermark", Length = 120)]
    public string Watermark { get; set; } = "";
    /// <summary>版权信息。</summary>
    [SugarColumn(ColumnName = "copyright", Length = 200)]
    public string Copyright { get; set; } = "";
    /// <summary>备案信息。</summary>
    [SugarColumn(ColumnName = "icp", Length = 120)]
    public string Icp { get; set; } = "";
}

/// <summary>宿主站点配置，独立于真实企业目录。</summary>
[SugarTable("sys_system_branding")]
public sealed class SystemBranding : SiteBrand, IWorkspace
{
    /// <summary>全局管理员标识。</summary>
    public const long AdministratorId = 1;
    long IWorkspace.Id => Store.System;
    string IWorkspace.Code => "";
    string IWorkspace.Name => Title;
    int IWorkspace.TenantType => 0;
    int IWorkspace.Status => (int)CommonStatusEnum.Enabled;
    DateTime? IWorkspace.ExpireTime => null;
    string? IWorkspace.SessionStamp => null;
    string[]? IWorkspace.LanguageCodes => null;
    long IWorkspace.AdminUserId => AdministratorId;
}
