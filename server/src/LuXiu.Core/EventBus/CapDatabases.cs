using DotNetCore.CAP;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.MySql;
using DotNetCore.CAP.Persistence;
using DotNetCore.CAP.PostgreSql;
using DotNetCore.CAP.SqlServer;
using DotNetCore.CAP.Serialization;
using DotNetCore.CAP.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LuXiu.Core;

/// <summary>为每个物理库选择 CAP 存储，在与应用表相同的建库许可和分布式锁内完成初始化。</summary>
public sealed class CapDatabases(IOptions<CapOptions> options, ISnowflakeId ids, ISerializer serializer,
    ILoggerFactory logs, IServiceScopeFactory scopes, IDistributedLock locks) : IStorageInitializer, IDisposable
{
    internal sealed record Backend(IStorageInitializer Tables, IDataStorage Messages);
    private readonly Lazy<Backend> main = new(() =>
    {
        using var scope = scopes.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<Database>().Main.Db.CurrentConnectionConfig;
        return Create(config, options, ids, serializer, logs, locks);
    });

    internal Backend Main => main.Value;

    private static Backend Create(ConnectionConfig config, IOptions<CapOptions> options, ISnowflakeId ids,
        ISerializer serializer, ILoggerFactory logs, IDistributedLock locks)
    {
        if (config.DbType == DbType.MySql)
        {
            var cfg = Options.Create(new MySqlOptions { ConnectionString = config.ConnectionString });
            var tables = new MySqlStorageInitializer(logs.CreateLogger<MySqlStorageInitializer>(), cfg, options);
            return new(tables, new MySqlDataStorage(cfg, options, tables, serializer, ids));
        }
        if (config.DbType == DbType.Sqlite)
        {
            var cfg = Options.Create(new SqliteOptions { ConnectionString = config.ConnectionString });
            var tables = new SqliteStorageInitializer(logs.CreateLogger<SqliteStorageInitializer>(), cfg, options);
            return new(tables, new SqliteDataStorage(cfg, options, tables, serializer, ids));
        }
        if (config.DbType == DbType.SqlServer)
        {
            var cfg = Options.Create(new SqlServerOptions { ConnectionString = config.ConnectionString });
            var tables = new SqlServerStorageInitializer(logs.CreateLogger<SqlServerStorageInitializer>(), cfg, options);
            return new(tables, new SqlServerDataStorage(options, cfg, tables, serializer, ids));
        }
        if (config.DbType == DbType.PostgreSQL)
        {
            var cfg = Options.Create(new PostgreSqlOptions { ConnectionString = config.ConnectionString });
            var tables = new PostgreSqlStorageInitializer(logs.CreateLogger<PostgreSqlStorageInitializer>(), cfg, options);
            return new(tables, new PostgreSqlDataStorage(cfg, options, tables, serializer, ids));
        }
        if (config.DbType == DbType.Oracle)
        {
            var storage = new OracleCapStorage(config, options.Value, ids, serializer, locks);
            return new(storage, storage);
        }
        throw new Fault(ErrorCodes.TenantDbTypeInvalid);
    }

    internal Backend Resolve(long id)
    {
        if (id == Store.System) return Main;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        if (db.Workspace(id) is not Tenant { TenantType: 2 } tenant) throw Fault.Denied();
        return Create(db.Route(tenant), options, ids, serializer, logs, locks);
    }

    // CAP 的重试、延迟调度和回收按物理库各访问一次。一次读取完整路由，避免为每个独立库重查宿主。
    internal async Task Visit(Func<Backend, Store, Task> action, CancellationToken stop = default)
    {
        stop.ThrowIfCancellationRequested();
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        await action(Main, db.Main).ConfigureAwait(false);
        var dedicated = db.Main.Rows<Tenant>().Where(t => t.Status == 1 && t.TenantType == 2).ToList();
        foreach (var tenant in dedicated.Where(Enabled))
        {
            stop.ThrowIfCancellationRequested();
            try
            {
                var store = db.For(tenant);
                var backend = Create(store.Db.CurrentConnectionConfig, options, ids, serializer, logs, locks);
                await action(backend, store).ConfigureAwait(false);
            }
            catch (Exception error) when (!stop.IsCancellationRequested)
            {
                logs.CreateLogger<CapDatabases>().LogWarning("CAP storage unavailable for {TenantId} ({ErrorType})",
                    tenant.Id, error.GetType().Name);
            }
        }
    }

    internal void Prepare(Store store, bool apply, CancellationToken lost)
    {
        var tables = Create(store.Db.CurrentConnectionConfig, options, ids, serializer, logs, locks).Tables;
        // MySQL / SQLite 将句点视作表名的一部分，SQL Server / PostgreSQL 使用独立的 cap schema。
        var schema = store.Db.CurrentConnectionConfig.DbType is DbType.SqlServer or DbType.PostgreSQL;
        var existing = (schema
            ? store.Db.Ado.SqlQuery<string>("SELECT table_name FROM information_schema.tables WHERE table_schema = 'cap'")
            : store.Db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var expected = new List<string> { tables.GetPublishedTableName(), tables.GetReceivedTableName() };
        if (options.Value.UseStorageLock && tables is not OracleCapStorage) expected.Add(tables.GetLockTableName());
        var missing = expected.FirstOrDefault(t => !existing.Contains(schema ? t.Split('.').Last().Trim('"') : t));
        if (missing == null) return;
        if (!apply) throw EntitySchemaSync.Conflict(missing, "table", missing);
        tables.InitializeAsync(lost).GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (main.IsValueCreated && main.Value.Messages is IDisposable disposable) disposable.Dispose();
    }

    // Bootstrap 及独立库开户已经在 schema:bootstrap 租约内完成检查。后台组件不能绕过只读开关建表。
    Task IStorageInitializer.InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    string IStorageInitializer.GetPublishedTableName() => Main.Tables.GetPublishedTableName();
    string IStorageInitializer.GetReceivedTableName() => Main.Tables.GetReceivedTableName();
    string IStorageInitializer.GetLockTableName() => Main.Tables.GetLockTableName();
}
