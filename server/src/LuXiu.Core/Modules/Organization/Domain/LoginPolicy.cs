namespace LuXiu.Core;

/// <summary>登录计数与锁定窗口，过期后重新计数。</summary>
public sealed record LoginPolicy(int MaxAttempts, int Minutes)
{
    /// <summary>计算剩余锁定秒数，向上取整。</summary>
    public static int RetryAfter(User user, DateTime now) =>
        user.LockedUntil is { } until ? Math.Max(0, (int)Math.Ceiling((until - now).TotalSeconds)) : 0;

    /// <summary>记录一次失败并计算剩余机会。</summary>
    public int Failed(User user, DateTime now)
    {
        if (user.LockedUntil <= now) user.FailedLoginCount = 0;
        user.LockedUntil = ++user.FailedLoginCount >= MaxAttempts ? now.AddMinutes(Minutes) : null;
        return Math.Max(0, MaxAttempts - user.FailedLoginCount);
    }
}
