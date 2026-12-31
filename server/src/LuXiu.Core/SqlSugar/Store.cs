namespace LuXiu.Core;

/// <summary>带租户与软删除过滤的数据库访问入口。</summary>
public sealed partial class Store : IDisposable
{
    /// <summary>系统宿主域标识，企业表中没有对应记录。</summary>
    public const long System = IWorkspace.SystemId;
    /// <summary>主库连接配置标识。</summary>
    public const string MainConfigId = "main";
    internal AuditChangeService? Changes { get; set; }
    // 每个 Store 持有独立客户端，避免同一异步流的共享库连接相互覆盖过滤器和事务。
    private readonly SqlSugarClient client;
    /// <summary>租户标识。</summary>
    public long TenantId { get; }
    /// <summary>应用了全局过滤器的数据库客户端。</summary>
    public ISqlSugarClient Db { get; }
    /// <summary>当前写入主体。</summary>
    public Actor Actor { get; set; } = Actor.System;

    /// <summary>当前数据域的写入归属。</summary>
    public long Owner => TenantId;
    internal Store? Baseline { get; init; }
    /// <summary>主库宿主域。</summary>
    public Store Global => Baseline ?? this;
    internal IDictionaryRevision? Revision { get; init; }
    private readonly HashSet<long> invalidations = [];
    internal Action<long>? ScheduleChanged { get; init; }
    private readonly HashSet<long> reschedule = [];

    // 账号目录随用户生命周期同步。调度配置和租户状态的更改在提交后通知调度器。
    private void NotifyWrite(EntityBase row)
    {
        if (row is User user)
        {
            var id = user.Id;
            if (committed != null && !Equals(Db.CurrentConnectionConfig.ConfigId, MainConfigId))
                AfterCommit(() => AccountDirectoryService.Synchronize(this, id));
            else AccountDirectoryService.Synchronize(this, id);
        }
        NotifySchedule(row);
    }

    private void NotifySchedule(EntityBase row)
    {
        if (row is not (ScheduledTask or LogArchiveSetting or Tenant or Parameter { Code: "log_archive.zone" })) return;
        var id = row is Tenant ? row.Id : Owner;
        if (committed == null) ScheduleChanged?.Invoke(id);
        else if (reschedule.Add(id)) AfterCommit(() => ScheduleChanged?.Invoke(id));
    }

    /// <summary>事务提交后合并刷新指定域的配置修订号。</summary>
    public void Invalidate(long? target = null)
    {
        var tenant = target ?? TenantId;
        if (committed == null) Revision?.Invalidate(tenant);
        else if (invalidations.Add(tenant)) AfterCommit(() => Revision?.Invalidate(tenant));
    }


    /// <summary>创建带租户与软删除过滤的连接。</summary>
    public Store(ConnectionConfig config, long tenantId, ISchemaPlan? plan = null)
    {
        Plan = plan;
        TenantId = tenantId;
        // CodeFirst 仅补充或调整模型列，绝不因应用未映射就删除物理列。
        config.ConfigureExternalServices ??= new();
        config.ConfigureExternalServices.EntityNameService += (_, model) => model.IsDisabledDelete = true;
        client = new SqlSugarClient(config);
        Db = client;
        Db.QueryFilter.AddTableFilter<ISoftDelete>(row => !row.IsDeleted);
        var owner = tenantId;
        Db.QueryFilter.AddTableFilter<ITenantIdFilter>(row => row.TenantId == owner);
    }


    internal ISchemaPlan? Plan { get; }

    /// <summary>创建或升级当前迁移指定的实体表。</summary>
    internal void InitializeModels(Type[] models)
    {
        var codeFirst = Db.CodeFirst;
        if (Db.CurrentConnectionConfig.DbType == DbType.Sqlite)
            codeFirst = new AuditSqliteCodeFirst { Context = codeFirst.Context };
        if (Db.CurrentConnectionConfig.DbType == DbType.MySql)
            codeFirst = new SafeMySqlCodeFirst { Context = codeFirst.Context };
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
            if (batch[0] is BaselineEntry or InterfacePack or Menu or Region) Invalidate();
            foreach (var row in batch) NotifyWrite(row);
        }
    }

    /// <summary>插入记录并填写审计字段。</summary>
    public T Add<T>(T row) where T : EntityBase, new()
    {
        PrepareInsert(row);
        Db.Insertable(row).ExecuteCommand();
        Changes?.Capture(null, row);
        if (row is BaselineEntry or InterfacePack or Menu or Region) Invalidate();
        NotifyWrite(row);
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
        if (row is BaselineEntry or InterfacePack or Menu or Region) Invalidate();
        NotifyWrite(row);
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
        finally { committed = null; invalidations.Clear(); reschedule.Clear(); }
        foreach (var notify in callbacks) notify();
        return result;
    }

    /// <summary>释放数据库作用域。</summary>
    public void Dispose() => client.Dispose();
}
