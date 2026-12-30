namespace LuXiu.Core;

/// <summary>主库与独立租户库的启动初始化。</summary>
public sealed class Bootstrap(Database db, IConfiguration cfg, IDistributedLock locks, IEnumerable<IModuleSeed> seeds,
    IDictionaryRevision dictionaryRevision)
{
    /// <summary>初始化表结构并补齐缺失种子。</summary>
    public void Initialize() => db.RunAsSystem(() =>
    {
        var checks = new StartupChecks(cfg);
        using var lease = AcquireStartupLock(checks);
        var main = db.Main;
        checks.Prepare(main, lease.Lost);
        lease.Lost.ThrowIfCancellationRequested();
        if (checks.Seed) main.Atomic(() =>
        {
            ParameterSeed.Apply(main, cfg);
            if (!main.Rows<Tenant>().Any(t => t.Id == Store.Platform))
            {
                var seed = new PlatformSeed(cfg.GetSection("Bootstrap"));
                var tenant = seed.CreateTenant();
                var user = seed.CreateAdmin(tenant, Parameters.MinPassword(main, cfg));
                main.Add(tenant);
                user.OrgId = main.Add(TenantService.CreateRoot(main, cfg, tenant)).Id;
                main.Actor.StampCreation(user);
                user.CreatedAt = user.UpdatedAt = DateTime.UtcNow;
                main.Db.Insertable(user).ExecuteCommand();
            }
            LanguageSeed.Apply(main, cfg, dictionaryRevision);
            StorageSeed.Apply(main);
            foreach (var seed in seeds) seed.Apply(main);
            ScheduledTaskSeed.Apply(main, cfg);
            OpenCatalog.Seed(main, cfg);
            MenuSeed.Apply(main);
            DictionarySeed.Apply(main, dictionaryRevision);
            lease.Lost.ThrowIfCancellationRequested();
            checks.Checkpoint();
            return true;
        });
        foreach (var tenant in main.Rows<Tenant>().Where(t => t.Id != Store.Platform && t.Status == 1 && (t.TenantType == 2 || checks.Seed)).ToList())
        {
            lease.Lost.ThrowIfCancellationRequested();
            var store = db.For(tenant);
            if (tenant.TenantType == 2) checks.Prepare(store, lease.Lost);
            if (checks.Seed)
            {
                MenuSeed.Apply(store);
                ParameterSeed.Apply(store, cfg);
                LanguageSeed.Apply(store, cfg, dictionaryRevision);
                DictionarySeed.Apply(store, dictionaryRevision);
                ScheduledTaskSeed.EnsureApproval(store, cfg);
                foreach (var seed in seeds) seed.UpgradeTenant(store);
            }
        }
        return true;
    });

    private ILockLease AcquireStartupLock(StartupChecks checks)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed < checks.LockWait)
        {
            checks.Checkpoint();
            var lease = locks.TryAcquire("schema:bootstrap");
            if (lease != null) return lease;
            Thread.Sleep(100);
        }
        throw new TimeoutException("Schema initialization lock timed out.");
    }
}
