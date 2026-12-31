using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

// A separate filtered handle for each tenant, including tenants sharing the main database.
/// <summary>请求内的租户数据库路由与审计主体管理。</summary>
public sealed class Database(IConfiguration cfg, IDataProtectionProvider protection, ISchemaPlan plan, Microsoft.Extensions.Logging.ILogger<Database> logger, IDictionaryRevision revision, TaskRegistryService plans) : IDisposable
{
    private readonly Dictionary<long, Store> stores = [];
    private readonly IDataProtector protector = protection.CreateProtector("LuXiu.Db.v1");
    private AuditChangeService? changes;
    /// <summary>仅请求期间记录变更，覆盖主库及独立租户库。</summary>
    public AuditChangeService TrackChanges()
    {
        changes = new();
        foreach (var store in stores.Values) store.Changes = changes;
        return changes;
    }
    private Actor actor = Actor.System;
    /// <summary>主库存储。</summary>
    public Store Main => Open(0, () => MainConfig);
    private Store? context;
    /// <summary>当前请求或后台任务的数据域。</summary>
    public Store Context => context ?? Main;
    /// <summary>选定已解析的目标租户。</summary>
    public void SelectTenant(IWorkspace tenant) => context = For(tenant);
    /// <summary>后台任务结束后恢复调用方数据域。</summary>
    public void InTenant(IWorkspace tenant, Action action)
    {
        var previous = context;
        SelectTenant(tenant);
        try { action(); }
        finally { context = previous; }
    }

    /// <summary>绑定临时数据域，在回调结束后恢复请求或调度器原有数据域。</summary>
    public IDisposable Enter(Store store)
    {
        var previous = context;
        context = store;
        return new RestoreContext(() => context = previous);
    }

    private sealed class RestoreContext(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }

    private ConnectionConfig MainConfig
    {
        get
        {
            var type = cfg.Number("DataSource:DbType", 0, 4);
            return Config(Store.MainConfigId, type, StoragePaths.MainConnection(cfg, type));
        }
    }

    private static ConnectionConfig Config(string key, int type, string connection) => new()
    {
        ConfigId = key, DbType = type switch {
            0 => DbType.MySql, 1 => DbType.SqlServer, 2 => DbType.Sqlite, 3 => DbType.Oracle,
            4 => DbType.PostgreSQL, _ => throw new Fault(ErrorCodes.TenantDbTypeInvalid)
        },
        ConnectionString = connection, IsAutoCloseConnection = true, InitKeyType = InitKeyType.Attribute
    };

    /// <summary>将当前和后续存储的操作者设为登录用户。</summary>
    public void SetActor(User user) => SetActor(new Actor(user.Id, user.RealName));

    /// <summary>将当前和后续存储的操作者设为已认证的开放应用。</summary>
    public void SetActor(OpenApiApp application) =>
        SetActor(new Actor(application.Id, application.Name, ActorTypes.OpenApi));

    private void SetActor(Actor current)
    {
        actor = current;
        foreach (var store in stores.Values) store.Actor = actor;
    }

    internal T RunAsSystem<T>(Func<T> operation)
    {
        var previous = actor;
        SetActor(Actor.System);
        try { return operation(); }
        finally { SetActor(previous); }
    }

    private Store Open(long id, Func<ConnectionConfig> config)
    {
        if (!stores.TryGetValue(id, out var store))
        {
            store = new Store(config(), id, plan) { Actor = actor, Changes = changes, Baseline = id == Store.System ? null : Main, Revision = revision, ScheduleChanged = plans.Changed };
            stores.Add(id, store);
            ConfigureSession(store);
        }
        return store;
    }

    private void ConfigureSession(Store store)
    {
        var client = store.Db;
        if (client.Ado.Connection is MySqlConnector.MySqlConnection mysql)
            mysql.StateChange += (_, state) =>
            {
                if (state.CurrentState != System.Data.ConnectionState.Open) return;
                using var command = new MySqlConnector.MySqlCommand("SET time_zone = '+00:00'", mysql);
                command.ExecuteNonQuery();
            };
        var diagnostics = cfg.GetSection("Database:SqlDiagnostics");
        var enabled = diagnostics.Switch("PrintSqlSummaryToConsole");
        var slow = diagnostics.Switch("LogSlowSql");
        if (!enabled && !slow) return;
        var threshold = StartupChecks.Duration(diagnostics, "SlowSqlThreshold");
        client.Aop.OnLogExecuted = (sql, _) =>
        {
            var elapsed = client.Ado.SqlExecutionTime;
            var operation = sql.TrimStart().Split(' ', 2)[0].ToUpperInvariant();
            if (operation is not ("SELECT" or "UPDATE" or "INSERT" or "DELETE")) operation = "OTHER";
            if (slow && elapsed >= threshold) OperationsService.Sample(store.Owner, operation, elapsed.TotalMilliseconds);
            if (slow && elapsed >= threshold) logger.LogWarning("Slow SQL {Operation} {ElapsedMs}ms", operation, elapsed.TotalMilliseconds);
            else if (enabled) logger.LogInformation("SQL {Operation} {ElapsedMs}ms", operation, elapsed.TotalMilliseconds);
        };
    }

    /// <summary>保护数据库连接配置。</summary>
    public string Protect(string connection) => protector.Protect(connection);

    internal string Unprotect(string value) => protector.Unprotect(value);
    private string Resolve(string value, Tenant t)
    {
        TenantRules.ValidateConnection(t, value);
        if (t.DbType == 2) return StoragePaths.Sqlite(cfg, null, $"tenant-{t.ConfigId}.db");
        return value;
    }

    /// <summary>按隔离类型构造主从连接配置。</summary>
    public ConnectionConfig Route(Tenant t)
    {
        if (t.TenantType == 1) return MainConfig;
        var connection = t.Connection.Length == 0 ? "" : protector.Unprotect(t.Connection);
        var result = Config(t.ConfigId, t.DbType, Resolve(connection, t));
        if (t.SlaveConnections.Length > 0)
        {
            if (t.DbType == 2) throw new Fault(ErrorCodes.TenantSqliteReplicasUnsupported);
            var slaves = JsonSerializer.Deserialize<string[]>(protector.Unprotect(t.SlaveConnections))!;
            result.SlaveConnectionConfigs = slaves.Select(s => new SlaveConnectionConfig {
                ConnectionString = Resolve(s, t), HitRate = 1
            }).ToList();
        }
        return result;
    }
    /// <summary>规范化登录及公开资源的域名，并查找绑定企业。</summary>
    internal Tenant? BoundTenant(string? host)
    {
        var domain = host?.Split(':')[0].Trim().TrimEnd('.').ToLowerInvariant();
        return string.IsNullOrEmpty(domain) ? null : Main.Rows<Tenant>().First(t => t.Host == domain);
    }

    /// <summary>按数据域标识解析宿主品牌或真实企业。</summary>
    public IWorkspace Workspace(long id) => id == Store.System
        ? Main.Rows<SystemBranding>().First() ?? throw Fault.Missing()
        : Main.Get<Tenant>(id);

    /// <summary>宿主及当前有效企业。</summary>
    public IEnumerable<IWorkspace> ActiveWorkspaces() =>
        Main.Rows<Tenant>().Where(t => t.Status == 1).ToList().Where(Enabled).Cast<IWorkspace>()
            .Prepend(Workspace(Store.System));

    /// <summary>按数据域选择隔离存储。</summary>
    public Store For(IWorkspace workspace) => workspace switch
    {
        SystemBranding => Main,
        Tenant t when t.Id > 0 => Open(t.Id, () => Route(t)),
        _ => throw Fault.Missing()
    };

    /// <summary>通过已验证的数据域编号选择存储。</summary>
    public Store For(long id) => id == Store.System ? Main :
        stores.TryGetValue(id, out var store) ? store : For(Workspace(id));
    /// <summary>释放请求内打开的存储。</summary>
    public void Dispose()
    {
        foreach (var store in stores.Values) store.Dispose();
    }
}
