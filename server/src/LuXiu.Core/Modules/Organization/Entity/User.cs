using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>账号、组织归属与登录状态。</summary>
[SugarTable("sys_user")]
[SugarIndex("uq_sys_user_tenant_account", nameof(TenantId), OrderByType.Asc, nameof(Account), OrderByType.Asc, true)]
public sealed class User : EntityBaseTenantOrg
{
    /// <summary>已分配角色标识列表。</summary>
    [SugarColumn(IsIgnore = true)] public long[] RoleIds { get; set; } = [];
    /// <summary>与角色标识列表按相同顺序排列的本租户角色名称。</summary>
    [SugarColumn(IsIgnore = true)] public string[] RoleNames { get; set; } = [];
    /// <summary>自动生成时一次性返回的初始密码。</summary>
    [SugarColumn(IsIgnore = true)] public string? InitialPassword { get; set; }
    /// <summary>组织名称。</summary>
    [SugarColumn(IsIgnore = true)] public string OrgName { get; set; } = "";
    /// <summary>岗位名称。</summary>
    [SugarColumn(IsIgnore = true)] public string PosName { get; set; } = "";
    /// <summary>登录账号。</summary>
    [SugarColumn(ColumnName = "account", Length = 64)]
    public string Account { get; set; } = "";
    /// <summary>密码哈希。</summary>
    [JsonIgnore]
    [SugarColumn(ColumnName = "password_hash", Length = 512)]
    public string PasswordHash { get; set; } = "";
    /// <summary>真实姓名。</summary>
    [SugarColumn(ColumnName = "real_name", Length = 64)]
    public string RealName { get; set; } = "";
    /// <summary>工号。</summary>
    [SugarColumn(ColumnName = "job_num", Length = 32)]
    public string JobNum { get; set; } = "";
    /// <summary>直属主管账号标识。</summary>
    [SugarColumn(ColumnName = "manager_user_id", IsNullable = true)]
    public long? ManagerUserId { get; set; }
    /// <summary>直属主管真实姓名，仅用于回显。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? ManagerName { get; set; }
    /// <summary>入职日期，不含时区和时间。</summary>
    [SugarColumn(ColumnName = "join_date", ColumnDataType = "date", IsNullable = true)]
    public DateOnly? JoinDate { get; set; }
    /// <summary>账号排序号。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>账号备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>昵称。</summary>
    [SugarColumn(ColumnName = "nick_name", Length = 64)]
    public string NickName { get; set; } = "";
    /// <summary>联系电话。</summary>
    [SugarColumn(ColumnName = "phone", Length = 32)]
    public string Phone { get; set; } = "";
    /// <summary>电子邮箱。</summary>
    [SugarColumn(ColumnName = "email", Length = 128)]
    public string Email { get; set; } = "";
    /// <summary>头像地址。</summary>
    [SugarColumn(ColumnName = "avatar", Length = 512)]
    public string Avatar { get; set; } = "";
    /// <summary>性别，0未知，1男，2女。</summary>
    [SugarColumn(ColumnName = "gender", IsNullable = true)]
    public int? Gender { get; set; }
    /// <summary>岗位标识。</summary>
    [SugarColumn(ColumnName = "pos_id")]
    public long PosId { get; set; }
    /// <summary>账号类型，999为系统超管，888为租户管理员，777为普通用户。</summary>
    [SugarColumn(ColumnName = "account_type")]
    public int AccountType { get; set; } = 777;
    /// <summary>员工在职状态。</summary>
    [SugarColumn(ColumnName = "employee_status", Length = 64)]
    public string EmployeeStatus { get; set; } = "";
    /// <summary>用工类型。</summary>
    [SugarColumn(ColumnName = "employment_type", Length = 64)]
    public string EmploymentType { get; set; } = "";
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>是否要求修改初始密码。</summary>
    [SugarColumn(ColumnName = "must_change_password")]
    public bool MustChangePassword { get; set; }
    /// <summary>最近登录时间。</summary>
    [SugarColumn(ColumnName = "last_login_at", IsNullable = true)]
    public DateTime? LastLoginAt { get; set; }
    /// <summary>是否已启用动态口令。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "totp_enabled", DefaultValue = "0")]
    public bool TotpEnabled { get; set; }
    /// <summary>按租户和用户隔离保护的动态口令密钥。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "encrypted_totp_secret", Length = 512, IsNullable = true)]
    public string? EncryptedTotpSecret { get; set; }
    /// <summary>已消费的最近时间步，普通资料编辑不得覆盖。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "totp_last_step", IsNullable = true, IsOnlyIgnoreUpdate = true)]
    public long? TotpLastStep { get; set; }
    /// <summary>用户身份安全标记。</summary>
    [JsonIgnore]
    [SugarColumn(ColumnName = "security_stamp", Length = 64)]
    public string SecurityStamp { get; set; } = "";
    /// <summary>本轮连续失败次数。</summary>
    [SugarColumn(ColumnName = "failed_login_count", DefaultValue = "0", IsOnlyIgnoreUpdate = true)]
    public int FailedLoginCount { get; set; }
    /// <summary>登录锁定截止时间。</summary>
    [SugarColumn(ColumnName = "locked_until", IsNullable = true, IsOnlyIgnoreUpdate = true)]
    public DateTime? LockedUntil { get; set; }
    /// <summary>主岗在首的全部任职。</summary>
    [SugarColumn(IsIgnore = true)]
    public long[] PosIds { get; set; } = [];
    /// <summary>主组织以外的附属组织标识。</summary>
    [SugarColumn(IsIgnore = true)] public long[] ExtraOrgIds { get; set; } = [];
    /// <summary>与附属组织标识同序的名称。</summary>
    [SugarColumn(IsIgnore = true)] public string[] ExtraOrgNames { get; set; } = [];
    /// <summary>全部岗位名称。</summary>
    [SugarColumn(IsIgnore = true)]
    public string[] PosNames { get; set; } = [];
    /// <summary>邮箱已由本人确认。</summary>
    [SugarColumn(ColumnName = "email_verified", DefaultValue = "0")]
    public bool EmailVerified { get; set; }
    /// <summary>下次登录的语种偏好。</summary>
    [SugarColumn(ColumnName = "language_code", Length = 32, IsNullable = true)]
    public string? LanguageCode { get; set; }
    /// <summary>临时口令有效期。</summary>
    [SugarColumn(ColumnName = "temporary_until", IsNullable = true), System.Text.Json.Serialization.JsonIgnore]
    public DateTime? TemporaryUntil { get; set; }
    /// <summary>登录失败等待期限。</summary>
    [SugarColumn(ColumnName = "wait_until", IsNullable = true, IsOnlyIgnoreUpdate = true)]
    public DateTime? WaitUntil { get; set; }
    /// <summary>本次初始密码的交付状态。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? Delivery { get; set; }
}
