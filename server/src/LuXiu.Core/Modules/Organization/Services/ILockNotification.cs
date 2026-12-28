namespace LuXiu.Core;

/// <summary>在账号锁定事务内登记管理员提醒。</summary>
public interface ILockNotification
{
    /// <summary>通知当前租户的有效管理员。</summary>
    void Locked(Store store, User account);
}
