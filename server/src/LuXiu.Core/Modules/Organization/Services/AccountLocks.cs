namespace LuXiu.Core;

/// <summary>按租户和账号串行校验登录，失败计数与锁定通知同事务提交。</summary>
public sealed class AccountLocks(Database db, TimeProvider clock, ILockNotification inbox, IConfiguration cfg)
{
    private LoginPolicy Policy(Store store)
    {
        var entries = store.Rows<Parameter>().Where(p => p.Code == ParameterSeed.Attempts ||
            p.Code == ParameterSeed.LockMinutes).ToList().ToDictionary(p => p.Code, p => p.DefaultValue);
        int Read(string key) => ParameterSeed.Number(cfg, key, entries.GetValueOrDefault(key));
        return new(Read(ParameterSeed.Attempts), Read(ParameterSeed.LockMinutes));
    }

    /// <summary>登录成功后重置失败计数，锁定期间返回剩余时间。</summary>
    public User Check(Store store, string account, string password) => Check(store, account, password, null);

    /// <summary>复核已认证身份，复用登录的失败计数、等待和锁定策略。</summary>
    public void VerifyPassword(Store store, User origin, string password)
    {
        if (origin.TenantId != store.Owner) throw Fault.Denied();
        using var context = db.Enter(store);
        Check(store, origin.Account, password, origin.Id);
    }

    private User Check(Store store, string account, string password, long? expectedId)
    {
        var policy = Policy(store);
        int Setting(string key) => int.Parse(Parameters.Resolve(db.Main, cfg, store, key));
        var threshold = Setting("auth.wait_threshold");
        var minutes = Setting("auth.wait_minutes");
        var (user, failure) = store.Atomic<(User?, Fault?)>(() =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            store.Db.Updateable<User>().SetColumns(u => u.Version == u.Version)
                .Where(u => u.TenantId == store.TenantId && u.Account == account && !u.IsDeleted).ExecuteCommand();
            var row = store.Rows<User>().First(u => u.Account == account && u.Status == 1);
            if (row == null || expectedId.HasValue && row.Id != expectedId) return (null, new Fault(ErrorCodes.LoginFailed));
            var retry = LoginPolicy.RetryAfter(row, now);
            if (retry > 0) return (null, new Fault(ErrorCodes.AccountLocked, ("retryAfter", retry)));
            if (row.WaitUntil > now)
                return (null, new Fault(ErrorCodes.LoginWait, ("retryAfter", (long)Math.Ceiling((row.WaitUntil.Value - now).TotalSeconds))));
            if (string.IsNullOrWhiteSpace(row.PasswordHash))
                return (null, new Fault(expectedId.HasValue ? ErrorCodes.LocalPasswordUnavailable : ErrorCodes.LoginFailed));
            if (Valid(row, password))
            {
                if (row.MustChangePassword && row.TemporaryUntil <= now) return (null, new Fault(ErrorCodes.TemporaryExpired));
                if (row.FailedLoginCount > 0 || row.LockedUntil != null) Reset(store, row.Id);
                if (!expectedId.HasValue && !row.MustChangePassword && store.TenantId != Store.Platform && Setting("auth.check_score_on_login") == 1 &&
                    !Input.Strong(password, Setting("auth.minimum_score")))
                {
                    row.MustChangePassword = true;
                    store.Save(row, row.Version);
                }
                return (row, null);
            }
            var left = policy.Failed(row, now);
            var wait = left > 0 && row.FailedLoginCount >= threshold ? now.AddMinutes(minutes) : (DateTime?)null;
            WriteState(store, row.Id, row.FailedLoginCount, row.LockedUntil, wait);
            if (wait != null) return (null, new Fault(ErrorCodes.LoginWait, ("retryAfter", (long)minutes * 60)));
            if (left > 0) return (null, new Fault(expectedId.HasValue ? ErrorCodes.CurrentPasswordInvalid : ErrorCodes.LoginFailed,
                ("remainingAttempts", left)));
            store.Add(new LockHistory { UserId = row.Id, Account = row.Account, LockedUntil = row.LockedUntil!.Value });
            inbox.Locked(store, row);
            return (null, new Fault(ErrorCodes.AccountLocked, ("retryAfter", policy.Minutes * 60)));
        });
        return user ?? throw failure!;
    }

    /// <summary>清除本租户指定账号的锁定标记。</summary>
    public static void Reset(Store store, long id) => store.Atomic(() =>
    {
        WriteState(store, id, 0, null, null);
        foreach (var entry in store.Rows<LockHistory>().Where(h => h.UserId == id && h.UnlockedAt == null && h.LockedUntil > DateTime.UtcNow).ToList())
        {
            entry.UnlockedAt = DateTime.UtcNow;
            store.Save(entry, entry.Version);
        }
        return true;
    });

    // 登录状态不参与资料编辑的版本竞争。常规 ORM 更新忽略这两列，仅此处定向写入。
    private static void WriteState(Store store, long id, int failures, DateTime? until, DateTime? wait) =>
        store.Db.Ado.ExecuteCommand(
            "UPDATE sys_user SET failed_login_count=@failures, locked_until=@until, wait_until=@wait WHERE tenant_id=@tenant AND id=@id AND is_deleted=0",
            new { failures, until, wait, tenant = store.TenantId, id });
}
