namespace LuXiu.Core;

/// <summary>按租户和账号串行校验登录，失败计数与锁定通知同事务提交。</summary>
public sealed class AccountLockService(Database db, TimeProvider clock, ILockNotification inbox, IConfiguration cfg)
{
    private LoginPolicy Policy(Store store)
    {
        var limits = ParameterService.LockLimits(store, cfg);
        return new(limits.Attempts, limits.Minutes);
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

    /// <summary>独立验密。同名账号有密码匹配时，不给其他企业的用户累积失败次数。</summary>
    internal List<(IWorkspace Tenant, User User)> Match((IWorkspace Tenant, User User)[] candidates,
        string password, CancellationToken ct)
    {
        var verified = candidates.Where(pair =>
        {
            ct.ThrowIfCancellationRequested();
            var row = pair.User;
            var now = clock.GetUtcNow().UtcDateTime;
            return LoginPolicy.RetryAfter(row, now) == 0 && !(row.WaitUntil > now) &&
                row.PasswordHash.Length > 0 && Valid(row, password);
        }).ToArray();
        var attempts = verified.Length > 0 ? verified : candidates;
        List<(IWorkspace Tenant, User User)> accepted = [];
        foreach (var (tenant, candidate) in attempts)
        {
            ct.ThrowIfCancellationRequested();
            var store = db.For(tenant);
            using var context = db.Enter(store);
            try
            {
                var row = Check(store, candidate.Account, password, null, candidate, verified.Length > 0);
                accepted.Add((tenant, row));
            }
            catch (Fault error) when (attempts.Length > 1 && error.Code is
                ErrorCodes.LoginFailed or ErrorCodes.LoginWait or ErrorCodes.AccountLocked or ErrorCodes.TemporaryExpired)
            {
                // 同时匹配多个归属时，不向匿名请求披露单个账号的状态和剩余次数。
            }
        }
        if (accepted.Count == 0) throw new Fault(ErrorCodes.LoginFailed);
        return accepted;
    }

    private User Check(Store store, string account, string password, long? expectedId,
        User? candidate = null, bool verified = false)
    {
        var policy = Policy(store);
        int Setting(string key) => int.Parse(ParameterService.Resolve(db.Main, cfg, store, key));
        var threshold = Setting("auth.wait_threshold");
        var minutes = Setting("auth.wait_minutes");
        var (user, failure) = store.Atomic<(User?, Fault?)>(() =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            store.Db.Updateable<User>().SetColumns(u => u.Version == u.Version)
                .Where(u => u.TenantId == store.TenantId && u.Account == account && !u.IsDeleted).ExecuteCommand();
            var row = store.Rows<User>().First(u => u.Account == account && u.Status == 1);
            if (row == null || expectedId.HasValue && row.Id != expectedId) return (null, new Fault(ErrorCodes.LoginFailed));
            // 已验密的候选必须仍是同一身份和凭据版本。目录过期、并发修改或密码重置均拒绝登录。
            if (candidate != null && (row.Id != candidate.Id || row.Version != candidate.Version ||
                row.SecurityStamp != candidate.SecurityStamp || row.PasswordHash != candidate.PasswordHash))
                return (null, new Fault(ErrorCodes.LoginFailed));
            var retry = LoginPolicy.RetryAfter(row, now);
            if (retry > 0) return (null, new Fault(ErrorCodes.AccountLocked, ("retryAfter", retry)));
            if (row.WaitUntil > now)
                return (null, new Fault(ErrorCodes.LoginWait, ("retryAfter", (long)Math.Ceiling((row.WaitUntil.Value - now).TotalSeconds))));
            if (string.IsNullOrWhiteSpace(row.PasswordHash))
                return (null, new Fault(expectedId.HasValue ? ErrorCodes.LocalPasswordUnavailable : ErrorCodes.LoginFailed));
            if (candidate == null ? Valid(row, password) : verified)
            {
                if (row.MustChangePassword && row.TemporaryUntil <= now) return (null, new Fault(ErrorCodes.TemporaryExpired));
                if (row.FailedLoginCount > 0 || row.LockedUntil != null) Reset(store, row.Id);
                if (!expectedId.HasValue && !row.MustChangePassword && store.TenantId != Store.System && Setting("auth.check_score_on_login") == 1 &&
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
