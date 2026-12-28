namespace LuXiu.Core;

/// <summary>单次邮件确认凭证，只保存摘要。</summary>
[SugarTable("sys_account_challenge")]
[SugarIndex("ix_challenge_user", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, false)]
public sealed class AccountChallenge : EntityBaseTenant
{
    /// <summary>用途</summary>
    [SugarColumn(ColumnName = "purpose", Length = 128)]
    public string Purpose { get; set; } = "";
    /// <summary>摘要</summary>
    [SugarColumn(ColumnName = "digest", Length = 128)]
    public string Digest { get; set; } = "";
    /// <summary>接收邮箱</summary>
    [SugarColumn(ColumnName = "address", Length = 128)]
    public string Address { get; set; } = "";
    /// <summary>用户编号</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>安全版本摘要</summary>
    [SugarColumn(ColumnName = "stamp", Length = 128)]
    public string Stamp { get; set; } = "";
    /// <summary>过期时间</summary>
    [SugarColumn(ColumnName = "expires_at")]
    public DateTime ExpiresAt { get; set; }
}
