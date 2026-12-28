namespace LuXiu.Core;

/// <summary>带租户与软删除过滤的数据库访问入口。</summary>
public sealed class Store : IDisposable
{
    /// <summary>默认平台租户标识。</summary>
    public const long Platform = 100000000000000;
    /// <summary>主库连接配置标识。</summary>
    public const string MainConfigId = "main";
    internal AuditChanges? Changes { get; set; }
    // 每个 Store 持有独立客户端，避免同一异步流的共享库连接相互覆盖过滤器和事务。
    private readonly SqlSugarClient client;
    /// <summary>租户标识。</summary>
    public long TenantId { get; }
    /// <summary>应用了全局过滤器的数据库客户端。</summary>
    public ISqlSugarClient Db { get; }
    /// <summary>当前写入主体。</summary>
    public Actor Actor { get; set; } = Actor.System;

    /// <summary>主连接默认读取平台租户。</summary>
    public long Owner => TenantId == 0 ? Platform : TenantId;

    /// <summary>创建带租户与软删除过滤的连接。</summary>
    public Store(ConnectionConfig config, long tenantId, ISchemaPlan? plan = null)
    {
        Plan = plan;
        TenantId = tenantId;
        client = new SqlSugarClient(config);
        Db = client;
        Db.QueryFilter.AddTableFilter<ISoftDelete>(row => !row.IsDeleted);
        var owner = tenantId == 0 ? Platform : tenantId;
        Db.QueryFilter.AddTableFilter<ITenantIdFilter>(row => row.TenantId == owner);
    }

    /// <summary>初始化主库或租户库表结构。</summary>
    public void InitializeTables() => SchemaMigrationRunner.For(this).Run(this);

    internal ISchemaPlan? Plan { get; }

    /// <summary>创建或升级当前迁移指定的实体表。</summary>
    public void InitializeModels(Type[] models)
    {
        var codeFirst = Db.CodeFirst;
        if (Db.CurrentConnectionConfig.DbType == DbType.Sqlite)
            codeFirst = new AuditSqliteCodeFirst { Context = codeFirst.Context };
        codeFirst.InitTables(models);
    }

    /// <summary>构造带全局过滤的查询。</summary>
    public ISugarQueryable<T> Rows<T>() where T : class, new() => Db.Queryable<T>();
    /// <summary>按标识读取有效记录。</summary>
    public T Get<T>(long id) where T : EntityBase, new() =>
        Rows<T>().First(x => x.Id == id) ?? throw Fault.Missing();

    private void PrepareInsert(EntityBase row)
    {
        if (row is ITenantIdFilter scoped)
        {
            scoped.TenantId = Owner;
        }
        if (row.Id == 0) row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
        row.UpdatedAt = row.CreatedAt = DateTime.UtcNow;
        Actor.StampCreation(row);
    }

    /// <summary>分批插入并统一填写审计字段。</summary>
    public void AddRange<T>(IEnumerable<T> rows) where T : EntityBase, new()
    {
        foreach (var batch in rows.Chunk(100))
        {
            foreach (var row in batch) PrepareInsert(row);
            Db.Insertable(batch).ExecuteCommand();
        }
    }

    /// <summary>插入记录并填写审计字段。</summary>
    public T Add<T>(T row) where T : EntityBase, new()
    {
        PrepareInsert(row);
        Db.Insertable(row).ExecuteCommand();
        Changes?.Capture(null, row);
        return row;
    }

    /// <summary>按版本更新记录及修改主体。</summary>
    public T Save<T>(T row, int? expected) where T : EntityBase, new()
    {
        var original = Changes == null ? null : Rows<T>().First(x => x.Id == row.Id);
        var old = row.Version;
        if (expected != null && old != expected) throw Fault.Conflict();
        if (row is ITenantIdFilter scoped && scoped.TenantId != Owner) throw Fault.Denied();
        row.UpdatedAt = DateTime.UtcNow;
        Actor.StampUpdate(row);
        row.Version++;
        var cmd = Db.Updateable(row).Where(x => x.Id == row.Id && x.Version == old && !x.IsDeleted);
        if (row is ITenantIdFilter) cmd.Where("tenant_id = @boundTenant", new { boundTenant = Owner });
        if (cmd.ExecuteCommand() != 1) throw Fault.Conflict();
        Changes?.Capture(original, row);
        return row;
    }

    /// <summary>按版本软删除记录。</summary>
    public void Remove<T>(T row) where T : EntityBase, new()
    {
        row.IsDeleted = true;
        Save(row, row.Version);
    }

    private List<Action>? committed;

    /// <summary>在当前事务提交后执行回调，回滚时丢弃。</summary>
    public void AfterCommit(Action action) =>
        (committed ?? throw new InvalidOperationException("An active transaction is required.")).Add(action);

    /// <summary>在本地事务内执行操作，失败时回滚。</summary>
    public T Atomic<T>(Func<T> work)
    {
        if (committed != null) return work();
        Db.Ado.BeginTran();
        var callbacks = committed = new List<Action>();
        T result;
        try
        {
            result = work();
            Db.Ado.CommitTran();
        }
        catch
        {
            Db.Ado.RollbackTran();
            throw;
        }
        finally { committed = null; }
        foreach (var notify in callbacks) notify();
        return result;
    }

    /// <summary>释放数据库作用域。</summary>
    public void Dispose() => client.Dispose();
}
