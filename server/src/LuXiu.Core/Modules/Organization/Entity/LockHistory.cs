namespace LuXiu.Core;

/// <summary>账号的每次锁定及解除记录。</summary>
[SugarTable("sys_account_lock_history")]
[SugarIndex("ix_lock_tenant_user", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, false)]
public sealed class LockHistory : EntityBaseTenant
{
    /// <summary>账号标识。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>登录名。</summary>
    [SugarColumn(ColumnName = "account", Length = 64)]
    public string Account { get; set; } = "";
    /// <summary>锁定原因码。</summary>
    [SugarColumn(ColumnName = "reason", Length = 32)]
    public string Reason { get; set; } = "LOGIN_FAILURES";
    /// <summary>自动解除时刻。</summary>
    [SugarColumn(ColumnName = "locked_until")]
    public DateTime LockedUntil { get; set; }
    /// <summary>实际解除时间。</summary>
    [SugarColumn(ColumnName = "unlocked_at", IsNullable = true)]
    public DateTime? UnlockedAt { get; set; }
    /// <summary>当前锁定状态。</summary>
    [SugarColumn(IsIgnore = true)]
    public bool Locked => UnlockedAt == null && LockedUntil > DateTime.UtcNow;
}
