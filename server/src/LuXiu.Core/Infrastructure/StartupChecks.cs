using System.Diagnostics;
using MySqlConnector;

namespace LuXiu.Core;

/// <summary>启动阶段分离连接重试、建库许可、版本升级与只读结构核验。</summary>
internal sealed class StartupChecks(IConfiguration cfg)
{
    private readonly IConfiguration init = cfg.GetSection("Database:Initialization");
    private readonly IConfiguration check = cfg.GetSection("Database:StartupCheck");
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly TimeSpan budget = Duration(cfg, "Database:Initialization:MaxInitializationTime");
    private bool Writes => !init.Switch("PreviewOnly") &&
        (init.Switch("AutoUpgrade") || init.Switch("ExitAfterInitialization"));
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

    internal void Prepare(Store store, CancellationToken lost)
    {
        void EnsureTime() { lost.ThrowIfCancellationRequested(); Checkpoint(); }
        EnsureTime();
        Connect(store, EnsureTime);
        var db = store.Db;
        var apply = Writes && init.Switch("InitializeTables");
        if (apply && !db.DbMaintenance.IsAnyTable("sys_schema_migration", false) &&
            db.DbMaintenance.GetTableInfoList(false).Any(t => t.Name.StartsWith("sys_", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Unversioned sys_ tables found. Verify the database before initialization.");
        EnsureTime();
        SchemaMigrationRunner.For(store).Run(store, apply, EnsureTime);
        EnsureTime();
        if (!check.Switch("CheckTableStructure")) return;
        var limit = Duration(check, "MaxStructureCheckTime");
        var timer = Stopwatch.StartNew();
        var tables = db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var type in store.Plan!.ExpectedTables(store.TenantId == 0))
        {
            var model = db.EntityMaintenance.GetEntityInfo(type);
            if (!tables.Contains(model.DbTableName)) throw new Fault(ErrorCodes.MigrationConflict);
            var columns = db.DbMaintenance.GetColumnInfosByTableName(model.DbTableName, false)
                .Select(c => c.DbColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (model.Columns.Any(c => !c.IsIgnore && !columns.Contains(c.DbColumnName ?? c.PropertyName)))
                throw new Fault(ErrorCodes.MigrationConflict);
            EnsureTime();
            if (timer.Elapsed > limit) throw new TimeoutException("Database structure check timed out.");
        }
    }

    private void Connect(Store store, Action checkpoint)
    {
        var wait = Duration(check, "MaxConnectionWait");
        var interval = Duration(check, "ConnectionRetryInterval");
        var timer = Stopwatch.StartNew();
        bool canCreate = store.TenantId == 0 && Writes && init.Switch("CreateDatabase");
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
