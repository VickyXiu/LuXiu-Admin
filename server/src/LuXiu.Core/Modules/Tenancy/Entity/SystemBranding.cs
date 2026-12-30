namespace LuXiu.Core;

/// <summary>身份、品牌及数据隔离所需的最小上下文。宿主不参与企业开户与授权。</summary>
public interface IWorkspace
{
    /// <summary>宿主域标识，不对应企业表记录。</summary>
    const long SystemId = 0;

    /// <summary>当前数据域，宿主为 0。</summary>
    long Id { get; }
    /// <summary>显示名称。</summary>
    string Name { get; }
    /// <summary>企业编码，宿主为空。</summary>
    string Code { get; }
    /// <summary>隔离方式，宿主为 0。</summary>
    int TenantType { get; }
    /// <summary>启用状态。</summary>
    int Status { get; }
    /// <summary>到期时间。</summary>
    DateTime? ExpireTime { get; }
    /// <summary>会话失效标记。</summary>
    string? SessionStamp { get; }
    /// <summary>本域语种限制。</summary>
    string[]? LanguageCodes { get; }
    /// <summary>内置管理员编号。</summary>
    long AdminUserId { get; }
    /// <summary>并发版本。</summary>
    int Version { get; }
    /// <summary>登录背景。</summary>
    string? LoginBackground { get; set; }
    /// <summary>站点标志。</summary>
    string Logo { get; set; }
    /// <summary>主标题。</summary>
    string Title { get; set; }
    /// <summary>副标题。</summary>
    string ViceTitle { get; set; }
    /// <summary>水印。</summary>
    string Watermark { get; set; }
    /// <summary>版权声明。</summary>
    string Copyright { get; set; }
    /// <summary>备案号。</summary>
    string Icp { get; set; }
}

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
