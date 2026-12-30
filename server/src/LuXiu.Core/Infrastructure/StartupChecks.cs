using System.Diagnostics;
using MySqlConnector;

namespace LuXiu.Core;

/// <summary>启动阶段分离连接重试、建库许可、版本升级与只读结构核验。</summary>
internal sealed class StartupChecks(IConfiguration cfg, CapDatabases messages)
{
    private readonly IConfiguration init = cfg.GetSection("Database:Initialization");
    private readonly IConfiguration check = cfg.GetSection("Database:StartupCheck");
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly TimeSpan budget = Duration(cfg, "Database:Initialization:MaxInitializationTime");
    private bool Writes => init.Switch("AutoUpgrade") && !init.Switch("PreviewOnly");
    internal bool Seed => Writes && init.Switch("InitializeSeedData");
    internal TimeSpan LockWait => Duration(init, "MaxLockWait");

    internal static TimeSpan Duration(IConfiguration section, string key)
    {
        var text = section.RequiredText(key);
        var unit = text.EndsWith("ms", StringComparison.Ordinal) ? "ms" : text.LastOrDefault().ToString();
        int scale = unit switch { "ms" => 1, "s" => 1000, "m" => 60000, _ => 0 };
        if (scale == 0 || !int.TryParse(text[..^unit.Length], out int n) || n <= 0 || n > int.MaxValue / scale)
            throw new InvalidOperationException($"Invalid duration for {section.GetSection(key).Path}.");
        return TimeSpan.FromMilliseconds(n * scale);
    }

    internal void Checkpoint()
    {
        if (elapsed.Elapsed >= budget) throw new TimeoutException("Database initialization timed out.");
    }

    internal ILockLease AcquireLock(IDistributedLock locks)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed < LockWait)
        {
            Checkpoint();
            var lease = locks.TryAcquire("schema:bootstrap");
            if (lease != null) return lease;
            Thread.Sleep(100);
        }
        throw new TimeoutException("Schema initialization lock timed out.");
    }

    internal void Prepare(Store store, CancellationToken lost, bool provision = false)
    {
        void EnsureTime() { lost.ThrowIfCancellationRequested(); Checkpoint(); }
        EnsureTime();
        if (provision && init.Switch("PreviewOnly"))
            throw EntitySchemaSync.Conflict("database", "provision", store.TenantId.ToString());
        if (provision && store.Db.CurrentConnectionConfig.DbType is not (DbType.MySql or DbType.Sqlite))
            store.Db.DbMaintenance.CreateDatabase();
        Connect(store, EnsureTime, provision);
        var apply = provision || Writes && init.Switch("InitializeTables");
        var validate = check.Switch("CheckTableStructure");
        if (!apply && !validate && !init.Switch("PreviewOnly")) return;
        var timer = Stopwatch.StartNew();
        var limit = Duration(check, "MaxStructureCheckTime");
        EntitySchemaSync.InitTable(store, apply, () =>
        {
            EnsureTime();
            if (!apply && timer.Elapsed > limit) throw new TimeoutException("Database structure check timed out.");
        });
        EnsureTime();
        messages.Prepare(store, apply, lost);
        EnsureTime();
    }

    private void Connect(Store store, Action checkpoint, bool provision)
    {
        var wait = Duration(check, "MaxConnectionWait");
        var interval = Duration(check, "ConnectionRetryInterval");
        var timer = Stopwatch.StartNew();
        bool canCreate = provision || store.TenantId == Store.System && Writes && init.Switch("CreateDatabase");
        while (true)
        {
            checkpoint();
            try
            {
                var probe = store.Db.Ado.Connection;
                if (probe.State != System.Data.ConnectionState.Open)
                {
                    probe.Open();
                    probe.Close();
                }
                return;
            }
            catch (MySqlException ex) when (ex.Number == 1049 && canCreate)
            {
                canCreate = false;
                var options = new MySqlConnectionStringBuilder(store.Db.CurrentConnectionConfig.ConnectionString);
                var name = options.Database;
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[a-zA-Z0-9_-]{1,64}\z")) throw;
                options.Database = "";
                using var server = new MySqlConnection(options.ConnectionString);
                server.Open();
                using var create = new MySqlCommand($"CREATE DATABASE IF NOT EXISTS `{name}` CHARACTER SET utf8mb4", server);
                create.ExecuteNonQuery();
            }
            catch (Exception ex) when ((ex is TimeoutException or System.Net.Sockets.SocketException ||
                ex is System.Data.Common.DbException { IsTransient: true }) && timer.Elapsed + interval <= wait)
            {
                Thread.Sleep(interval);
            }
        }
    }
}
