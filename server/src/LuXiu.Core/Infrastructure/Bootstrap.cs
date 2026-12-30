using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>主库与独立租户库的启动初始化。</summary>
public sealed class Bootstrap(Database db, IConfiguration cfg, IDistributedLock locks, IEnumerable<IModuleSeed> seeds,
    ILogger<Bootstrap> logger, CapDatabases messages)
{
    /// <summary>初始化表结构并补齐缺失种子。</summary>
    public void Initialize() => db.RunAsSystem(() =>
    {
        var checks = new StartupChecks(cfg, messages);
        using var lease = checks.AcquireLock(locks);
        var main = db.Main;
        void Prepare(Store store)
        {
            try { checks.Prepare(store, lease.Lost); }
            catch (Fault fault) when (fault.Code == ErrorCodes.MigrationConflict)
            {
                logger.LogError("Schema mismatch in domain {TenantId}: {Table} {Kind} {Name}",
                    store.Owner, fault.Details["table"], fault.Details["kind"], fault.Details["name"]);
                throw;
            }
        }
        Prepare(main);
        lease.Lost.ThrowIfCancellationRequested();
        if (checks.Seed) InitSeedData(main, checks, lease.Lost);
        foreach (var tenant in main.Rows<Tenant>().Where(t => t.Status == 1 && t.TenantType == 2).ToList().Where(Enabled))
            Prepare(db.For(tenant));
        return true;
    });

    private void InitSeedData(Store main, StartupChecks checks, CancellationToken lost) => main.Atomic(() =>
    {
        foreach (var seed in seeds)
        {
            lost.ThrowIfCancellationRequested();
            checks.Checkpoint();
            seed.Apply(main);
        }
        lost.ThrowIfCancellationRequested();
        checks.Checkpoint();
        return true;
    });
}
