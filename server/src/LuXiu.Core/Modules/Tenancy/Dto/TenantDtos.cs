using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core
{
    /// <summary>租户品牌、隔离模式及首次开户信息。</summary>
    /// <param name="Code">业务编码。</param>
    /// <param name="Name">名称。</param>
    /// <param name="TenantType">租户隔离方式，1为共享库，2为独立库。</param>
    /// <param name="Status">状态。</param>
    /// <param name="ExpireTime">到期时间。</param>
    /// <param name="Host">租户绑定域名。</param>
    /// <param name="Logo">租户标志地址。</param>
    /// <param name="Title">标题。</param>
    /// <param name="ViceTitle">副标题。</param>
    /// <param name="Watermark">水印文本。</param>
    /// <param name="Copyright">版权信息。</param>
    /// <param name="Icp">备案信息。</param>
    /// <param name="DbType">数据库类型编号（0=MySQL，1=SQL Server，2=SQLite，3=Oracle，4=PostgreSQL）。</param>
    /// <param name="ConfigId">数据库连接配置标识。</param>
    /// <param name="Connection">主库连接配置，编辑时留空保留原值。</param>
    /// <param name="SlaveConnections">从库连接列表的JSON字符串，编辑时留空保留原值。</param>
    /// <param name="Remark">备注。</param>
    /// <param name="AdminAccount">开户时使用的初始管理员账号。</param>
    /// <param name="AdminRealName">初始管理员姓名。</param>
    /// <param name="AdminPassword">初始管理员密码，留空时自动生成。</param>
    /// <param name="Version">乐观锁版本号。</param>
    public record TenantInput(string Code, string Name, [Required] int? TenantType = null, [Required] int? Status = null, DateTime? ExpireTime = null,
        string? Host = null, string? Logo = null, string? Title = null, string? ViceTitle = null, string? Watermark = null,
        string? Copyright = null, string? Icp = null, int? DbType = null, string? ConfigId = null, string? Connection = null,
        string? SlaveConnections = null, string? Remark = null, string? AdminAccount = null, string? AdminRealName = null,
        string? AdminPassword = null, int? Version = null)
    {
        /// <summary>开户时关联套餐。</summary>
        public long? PackageId { get; init; }
        /// <summary>开户时显式授权的菜单。</summary>
        public long[]? GrantedMenuIds { get; init; }
    }
}

/// <summary>管理端快捷启停，必须提交读取时的版本。</summary>
/// <param name="Status">1 启用，2 停用。</param>
/// <param name="Version">当前记录版本。</param>
public record StatusChange(
    [property: System.Text.Json.Serialization.JsonRequired] int Status,
    [property: System.Text.Json.Serialization.JsonRequired] int Version);

/// <summary>租户启停与版本条件。</summary>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record SetStatus(int Status, int? Version);

/// <summary>租户到期时间与续期版本条件。</summary>
/// <param name="ExpireTime">到期时间。</param>
/// <param name="Version">乐观锁版本号。</param>
public record Renewal(DateTimeOffset? ExpireTime, int? Version);
