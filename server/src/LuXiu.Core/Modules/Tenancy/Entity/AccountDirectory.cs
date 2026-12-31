namespace LuXiu.Core;

/// <summary>主库登录路由，仅保存可登录身份的归一化检索字段，不持有凭据。</summary>
[SugarTable("sys_account_directory")]
[SugarIndex("uq_account_directory_owner", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
[SugarIndex("ix_account_directory_account", nameof(Account), OrderByType.Asc)]
[SugarIndex("ix_account_directory_email", nameof(Email), OrderByType.Asc)]
public sealed class AccountDirectory : EntityBaseId
{
    /// <summary>账号归属域，宿主为 0。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
    /// <summary>归属库的用户标识。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>去除首尾空白并转小写的账号。</summary>
    [SugarColumn(ColumnName = "account", Length = 64)]
    public string Account { get; set; } = "";
    /// <summary>去除首尾空白并转小写的邮箱。</summary>
    [SugarColumn(ColumnName = "email", Length = 128)]
    public string Email { get; set; } = "";
    /// <summary>账号的联系方式，不作为登录标识。</summary>
    [SugarColumn(ColumnName = "phone", Length = 32)]
    public string Phone { get; set; } = "";
}
