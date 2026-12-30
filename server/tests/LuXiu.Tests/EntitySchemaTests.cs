using LuXiu.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task TenantDatabaseTypeCommentMatchesSchemaAndIsRepairedWithoutDataChanges()
    {
        const string expected = "数据库类型编号（0=MySQL，1=SQL Server，2=SQLite，3=Oracle，4=PostgreSQL）。";
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var main = services.GetRequiredService<Database>().Main;
        var db = main.Db;
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var config = services.GetRequiredService<IConfiguration>();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        var fields = db.EntityMaintenance.GetEntityInfo<Tenant>().Columns.Where(c => !c.IsIgnore)
            .ToDictionary(c => c.DbColumnName);
        Assert.Equal(expected, fields["db_type"].ColumnDescription);
        Assert.Equal("登录背景。", fields["login_background"].ColumnDescription);
        var tenant = main.Add(new Tenant { Code = "comments", Name = "书画展馆", DbType = 2, Status = 2 });
        var writes = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (Regex.IsMatch(sql, @"(?i)^\s*(insert|delete|update|alter|drop|create|replace|truncate)\b")) writes.Add(sql);
        };
        if (isolated.UseMySql)
        {
            string Comment() => db.Ado.GetString("SELECT COLUMN_COMMENT FROM information_schema.columns " +
                "WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='sys_tenant' AND COLUMN_NAME='db_type'");
            Assert.Equal(expected, Comment());
            db.Ado.ExecuteCommand("ALTER TABLE sys_tenant MODIFY COLUMN db_type int NOT NULL DEFAULT 4 COMMENT '本站登录背景图地址。'");
            Assert.Equal("本站登录背景图地址。", Comment());
            writes.Clear();
            config["Database:Initialization:PreviewOnly"] = "true";
            var drift = Assert.Throws<Fault>(bootstrap.Initialize);
            Assert.Equal(ErrorCodes.MigrationConflict, drift.Code);
            Assert.Equal("columnComment", drift.Details["kind"]);
            Assert.Equal("sys_tenant", drift.Details["table"]);
            Assert.Equal("db_type", drift.Details["name"]);
            Assert.Equal("本站登录背景图地址。", Comment());
            Assert.Empty(writes);
            config["Database:Initialization:PreviewOnly"] = "false";
            bootstrap.Initialize();
            Assert.Contains("db_type", Assert.Single(writes), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(expected, Comment());
            Assert.Equal("4", db.Ado.GetString("SELECT COLUMN_DEFAULT FROM information_schema.columns " +
                "WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='sys_tenant' AND COLUMN_NAME='db_type'"));
            writes.Clear();
        }
        bootstrap.Initialize();
        Assert.Empty(writes);
        var kept = main.Get<Tenant>(tenant.Id);
        Assert.Equal((tenant.Name, 2, tenant.Version), (kept.Name, kept.DbType, kept.Version));
        var table = (await client.Call("operations/schema/tables?keyword=sys_tenant")).AsArray()
            .Single(t => t!["tableName"]!.ToString() == "sys_tenant")!;
        var column = table["columns"]!.AsArray().Single(c => c!["columnName"]!.ToString() == "db_type")!;
        Assert.Equal(expected, column["columnComment"]!.ToString());
    }

    [Theory]
    [InlineData(SqlSugar.DbType.SqlServer)]
    [InlineData(SqlSugar.DbType.PostgreSQL)]
    [InlineData(SqlSugar.DbType.Oracle)]
    public void InferredColumnTypesUseTheirProviderMappingsWithoutConnecting(SqlSugar.DbType provider)
    {
        using var store = new Store(new SqlSugar.ConnectionConfig
        {
            DbType = provider, InitKeyType = SqlSugar.InitKeyType.Attribute,
            IsAutoCloseConnection = true,
            ConnectionString = provider == SqlSugar.DbType.PostgreSQL ? "Host=127.0.0.1;Port=1" : ""
        }, Store.System);
        var db = store.Db;
        var model = db.EntityMaintenance.GetEntityInfo<Tenant>();
        var column = model.Columns.Single(c => c.PropertyName == nameof(Tenant.Status));
        var actual = new SqlSugar.DbColumnInfo
        {
            DbColumnName = "status", IsNullable = column.IsNullable,
            DataType = db.Ado.DbBind.GetDbTypeName(column.PropertyInfo.PropertyType.Name.ToLowerInvariant())
        };
        Assert.False(EntitySchemaSync.Changed(db, model, column, actual));
        actual.DataType = "varchar";
        Assert.True(EntitySchemaSync.Changed(db, model, column, actual));
    }

    [Fact]
    public async Task DedicatedSchemaIsVerifiedOnReactivationAndEveryActiveStartup()
    {
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var config = services.GetRequiredService<IConfiguration>();
        var db = services.GetRequiredService<Database>();
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var system = new ApiTests(isolated);
        using var http = system.api;
        await system.Login();
        var created = await system.CreateTenant(2, isolated.Password);
        var tenant = db.Main.Get<Tenant>(long.Parse(Id(created)));
        var store = db.For(tenant);
        var owner = store.Get<User>(tenant.AdminUserId);
        bool HasRemark() => store.Db.DbMaintenance.IsAnyColumn("sys_org", "remark", false);
        store.Db.Ado.ExecuteCommand("ALTER TABLE sys_org DROP COLUMN remark");
        tenant.Status = 2;
        db.Main.Save(tenant, tenant.Version);
        bootstrap.Initialize();
        Assert.False(HasRemark());
        tenant.Status = 1;
        tenant.ExpireTime = DateTime.UtcNow.AddDays(-1);
        db.Main.Save(tenant, tenant.Version);
        bootstrap.Initialize();
        Assert.False(HasRemark());

        await system.Call($"tenants/{tenant.Id}/expire-time", new
        {
            expireTime = DateTimeOffset.UtcNow.AddDays(10), version = tenant.Version
        }, method: "PUT");
        Assert.True(HasRemark());
        Assert.Equal("", store.Get<Organization>(owner.OrgId).Remark);
        store.Db.DbMaintenance.DropIndex("uq_sys_org_tenant_code", "sys_org");
        config["Database:Initialization:PreviewOnly"] = "true";
        var drift = Assert.Throws<Fault>(bootstrap.Initialize);
        Assert.Equal(ErrorCodes.MigrationConflict, drift.Code);
        Assert.Equal("sys_org", drift.Details["table"]);
        Assert.Equal("uq_sys_org_tenant_code", drift.Details["name"]);
        Assert.Throws<Fault>(() => EntitySchemaSync.InitTable(store, false));
        config["Database:Initialization:PreviewOnly"] = "false";
        bootstrap.Initialize();
        EntitySchemaSync.InitTable(store, false);
        NoTenantMetadata(store);
    }

    [Fact]
    public async Task PreviewReportsDriftAndSyncRestoresOnlyMissingStructure()
    {
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var config = services.GetRequiredService<IConfiguration>();
        var main = services.GetRequiredService<Database>().Main;
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var db = main.Db;
        EntitySchemaSync.InitTable(main, false);
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        var row = main.Add(new Tenant { Code = "schema", Name = "Structure", Status = 2 });
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant ADD COLUMN extra_probe varchar(20)");
        db.Ado.ExecuteCommand("UPDATE sys_tenant SET extra_probe='preserved' WHERE code='schema'");
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant DROP COLUMN remark");
        db.DbMaintenance.DropIndex("ix_sys_tenant_host", "sys_tenant");
        var writes = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (Regex.IsMatch(sql, @"(?i)^\s*(insert|delete|update|alter|drop|create|replace|truncate)\b")) writes.Add(sql);
        };
        config["Database:Initialization:PreviewOnly"] = "true";
        Assert.Equal(ErrorCodes.MigrationConflict, Assert.Throws<Fault>(bootstrap.Initialize).Code);
        Assert.Empty(writes);
        Assert.False(db.DbMaintenance.IsAnyColumn("sys_tenant", "remark", false));
        var diff = (await client.Call("operations/schema/tables?keyword=sys_tenant")).AsArray()
            .Single(t => t!["tableName"]!.ToString() == "sys_tenant")!;
        Assert.Equal("remark", Assert.Single(diff["missingColumns"]!.AsArray())!.ToString());
        Assert.Equal("extra_probe", Assert.Single(diff["extraColumns"]!.AsArray())!.ToString());
        config["Database:Initialization:PreviewOnly"] = "false";
        bootstrap.Initialize();
        Assert.True(db.DbMaintenance.IsAnyColumn("sys_tenant", "remark", false));
        Assert.Equal("", main.Get<Tenant>(row.Id).Remark);
        Assert.Equal("preserved", db.Ado.GetString("SELECT extra_probe FROM sys_tenant WHERE code='schema'"));
        Assert.Contains(writes, sql => sql.Contains("ix_sys_tenant_host", StringComparison.OrdinalIgnoreCase));
        writes.Clear();
        bootstrap.Initialize();
        Assert.Empty(writes);
        db.DbMaintenance.DropIndex("ix_sys_tenant_host", "sys_tenant");
        writes.Clear();
        config["Database:Initialization:InitializeTables"] = "false";
        var missingIndex = Assert.Throws<Fault>(bootstrap.Initialize);
        Assert.Equal("index", missingIndex.Details["kind"]);
        Assert.Equal("ix_sys_tenant_host", missingIndex.Details["name"]);
        Assert.Empty(writes);
        db.DbMaintenance.DropIndex("ix_grant_tenant_time", "sys_tenant_feature_grant_history");
        db.DbMaintenance.DropIndex("uq_sys_tenant_code", "sys_tenant");
        writes.Clear();
        config["Database:Initialization:InitializeTables"] = "true";
        bootstrap.Initialize();
        EntitySchemaSync.InitTable(main, false);
        Assert.Equal(1, db.Ado.GetInt(isolated.UseMySql
            ? "SELECT COUNT(DISTINCT index_name) FROM information_schema.statistics WHERE table_schema=DATABASE() AND index_name='ix_sys_tenant_host'"
            : "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='ix_sys_tenant_host'"));
        Assert.Equal(3, writes.Count);
        Assert.All(writes, sql => Assert.Contains("index", sql, StringComparison.OrdinalIgnoreCase));
        var order = db.Ado.SqlQuery<string>(isolated.UseMySql
            ? "SELECT CONCAT(column_name, ':', collation) FROM information_schema.statistics WHERE table_schema=DATABASE() AND index_name='ix_grant_tenant_time' ORDER BY seq_in_index"
            : "SELECT name || ':' || CASE WHEN [desc] THEN 'D' ELSE 'A' END FROM pragma_index_xinfo('ix_grant_tenant_time') WHERE [key]=1 ORDER BY seqno");
        Assert.Equal(new[] { "tenant_id:A", "created_at:D" }, order);
        Assert.Equal(1, db.Ado.GetInt(isolated.UseMySql
            ? "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema=DATABASE() AND index_name='uq_sys_tenant_code' AND non_unique=0"
            : "SELECT COUNT(*) FROM pragma_index_list('sys_tenant') WHERE name='uq_sys_tenant_code' AND [unique]=1"));
    }

    [Fact]
    public void SchemaRepairWidensAndConvertsExistingColumnsWithoutLosingExtraDataOrIndexes()
    {
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var config = services.GetRequiredService<IConfiguration>();
        var main = services.GetRequiredService<Database>().Main;
        var bootstrap = services.GetRequiredService<Bootstrap>();
        var db = main.Db;
        var row = main.Add(new Tenant { Code = "conversion", Name = "台账", Status = 2 });
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant ADD extra_probe varchar(20) DEFAULT 'custom'");
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant DROP COLUMN remark");
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant ADD remark integer NULL");
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant DROP COLUMN watermark");
        db.Ado.ExecuteCommand("ALTER TABLE sys_tenant ADD watermark varchar(4) NOT NULL DEFAULT 'memo'");
        db.Ado.ExecuteCommand("CREATE INDEX ix_tenant_probe ON sys_tenant(extra_probe, remark)");
        config["Database:Initialization:AutoUpgrade"] = "false";
        config["Database:Initialization:ExitAfterInitialization"] = "true";
        var conflict = Assert.Throws<Fault>(bootstrap.Initialize);
        Assert.Equal(ErrorCodes.MigrationConflict, conflict.Code);
        Assert.Equal("sys_tenant", conflict.Details["table"]?.ToString());
        Assert.Equal("remark", conflict.Details["name"]?.ToString());
        Assert.Equal(1, db.Ado.GetInt("SELECT COUNT(*) FROM sys_tenant WHERE remark IS NULL"));
        config["Database:Initialization:AutoUpgrade"] = "true";
        bootstrap.Initialize();
        var fields = db.DbMaintenance.GetColumnInfosByTableName("sys_tenant", false).ToDictionary(c => c.DbColumnName);
        Assert.False(fields["remark"].IsNullable);
        Assert.Equal("varchar", fields["remark"].DataType, true);
        Assert.Equal(500, fields["remark"].Length);
        Assert.Equal(120, fields["watermark"].Length);
        Assert.Equal("", main.Get<Tenant>(row.Id).Remark);
        Assert.Equal("memo", main.Get<Tenant>(row.Id).Watermark);
        Assert.Equal("custom", db.Ado.GetString("SELECT extra_probe FROM sys_tenant WHERE code='conversion'"));
        Assert.Equal(1, db.Ado.GetInt(isolated.UseMySql
            ? "SELECT COUNT(DISTINCT index_name) FROM information_schema.statistics WHERE table_schema=DATABASE() AND index_name='ix_tenant_probe'"
            : "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='ix_tenant_probe'"));
        EntitySchemaSync.InitTable(main, false);
    }
}
