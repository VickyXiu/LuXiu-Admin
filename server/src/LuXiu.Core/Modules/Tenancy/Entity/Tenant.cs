using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>租户资料、有效期与数据库隔离设置。</summary>
[SugarTable("sys_tenant")]
[SugarIndex("uq_sys_tenant_code", nameof(Code), OrderByType.Asc, true)]
[SugarIndex("ix_sys_tenant_host", nameof(Host), OrderByType.Asc, false)]
public sealed class Tenant : EntityBase
{
    /// <summary>租户会话校验标记。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "session_stamp", Length = 32, IsNullable = true)]
    public string? SessionStamp { get; set; }
    /// <summary>是否为平台租户。</summary>
    [SugarColumn(IsIgnore = true)] public bool IsPlatform => Id == Store.Platform;
    /// <summary>是否配置主库连接。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasConnection => Connection.Length > 0;
    /// <summary>是否配置从库连接。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasSlaveConnections => SlaveConnections.Length > 0;
    /// <summary>脱敏主库连接。</summary>
    [SugarColumn(IsIgnore = true), JsonPropertyName("connection")] public string MaskedConnection => HasConnection ? "******" : "";
    /// <summary>脱敏从库连接列表。</summary>
    [SugarColumn(IsIgnore = true), JsonPropertyName("slaveConnections")] public string MaskedSlaves => HasSlaveConnections ? "******" : "";
    /// <summary>初始密码，自动生成时仅返回一次。</summary>
    [SugarColumn(IsIgnore = true)] public string? InitialPassword { get; set; }
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>租户隔离方式，1为共享库，2为独立库。</summary>
    [SugarColumn(ColumnName = "tenant_type")]
    public int TenantType { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>到期时间。</summary>
    [SugarColumn(ColumnName = "expire_time", IsNullable = true)]
    public DateTime? ExpireTime { get; set; }
    /// <summary>到期时间最近修改时间。</summary>
    [SugarColumn(ColumnName = "expiry_updated_at", IsNullable = true)]
    public DateTime? ExpiryUpdatedAt { get; set; }
    /// <summary>按上海日历日计算的剩余天数。</summary>
    [SugarColumn(IsIgnore = true)] public int? RemainingDays { get; set; }
    /// <summary>租户管理员标识。</summary>
    [SugarColumn(ColumnName = "admin_user_id")]
    public long AdminUserId { get; set; }
    /// <summary>租户绑定域名。</summary>
    [SugarColumn(ColumnName = "host", Length = 255)]
    public string Host { get; set; } = "";
    /// <summary>本站登录背景图地址。</summary>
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
    /// <summary>数据库类型编号。</summary>
    [SugarColumn(ColumnName = "db_type")]
    public int DbType { get; set; }
    /// <summary>数据库连接配置标识。</summary>
    [SugarColumn(ColumnName = "config_id", Length = 64)]
    public string ConfigId { get; set; } = "";
    /// <summary>受保护的主库连接字符串。</summary>
    [JsonIgnore]
    [SugarColumn(ColumnName = "connection", Length = 4096)]
    public string Connection { get; set; } = "";
    /// <summary>受保护的从库连接列表。</summary>
    [JsonIgnore]
    [SugarColumn(ColumnName = "slave_connections", Length = 8192)]
    public string SlaveConnections { get; set; } = "";
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>已完成到期结算的截止时间。</summary>
    [SugarColumn(ColumnName = "expired_at", IsNullable = true)]
    public DateTime? ExpiredAt { get; set; }
    /// <summary>企业启用语种，空表示继承。</summary>
    [SugarColumn(ColumnName = "language_codes", ColumnDataType = "longtext", IsNullable = true, IsJson = true)]
    public string[]? LanguageCodes { get; set; }
}
