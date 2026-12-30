using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task MigrationLedgerIsPerPhysicalDatabaseAndRepeatable()
    {
        await Login();
        var tenant = await CreateTenant(2);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        foreach (var store in new[] { db.Main, db.For(db.Main.Get<Tenant>(long.Parse(Id(tenant)))) })
        {
            var history = store.Rows<SchemaMigration>().ToList();
            if (store.TenantId == 0)
            {
                Assert.Equal(59, store.Db.DbMaintenance.GetTableInfoList(false).Count(t => t.Name.StartsWith("sys_")));
                AssertModuleLayout(store);
            }
            Assert.Contains(history, h => h.Version == "20261216_011");
            Assert.Equal(store.TenantId == 0, history.Any(h => h.Version == "20261216_012"));
            Assert.Contains(history, h => h.Version == "20261216_013");
            Assert.Contains(history, h => h.Version == "20261216_015");
            Assert.Equal(store.TenantId == 0, history.Any(h => h.Version == "20261216_014"));
            Assert.Contains(history, h => h.Version == "20261216_016");
            Assert.Equal(store.TenantId == 0, history.Any(h => h.Version == "20261216_017"));
            Assert.Equal(store.TenantId == 0, history.Any(h => h.Version == "20261216_018"));
            Assert.Contains(history, h => h.Version == "20261216_019");
            Assert.Contains(history, h => h.Version == "20261222_001");
            Assert.Contains(history, h => h.Version == "20261223_001");
            Assert.Equal(store.TenantId == 0, history.Any(h => h.Version == "20261223_002"));
            Assert.Contains(history, h => h.Version == "20261223_003");
            Assert.Contains(history, h => h.Version == "20261224_001");
            Assert.Contains(history, h => h.Version == "20261226_001");
            Assert.Contains(history, h => h.Version == "20261226_002");
            Assert.Contains(history, h => h.Version == "20261227_001");
            Assert.Contains(history, h => h.Version == "20261229_001");
            Assert.Contains(history, h => h.Version == "20261229_002");
            Assert.True(store.Db.DbMaintenance.IsAnyColumn("sys_interface_pack", "seed_snapshot", false));
            Assert.True(store.Db.DbMaintenance.IsAnyColumn("oa_process_task", "due_at", false));
            Assert.True(store.Db.DbMaintenance.IsAnyColumn("oa_process_record", "signature_file_id", false));
            Assert.Equal(new[] { "cc", "comment", "def", "delegate", "delivery", "instance", "node", "record", "task", "version" }
                    .Select(s => "oa_process_" + s),
                store.Db.DbMaintenance.GetTableInfoList(false).Select(t => t.Name).Where(n => n.StartsWith("oa_process_")).Order());
            Assert.True(store.Db.DbMaintenance.IsAnyColumn("sys_form_schema", "published_schema_json", false));
            Assert.True(store.Rows<DictType>().Any(t => t.Code == "oa_process_category"));
            Assert.All(history, row =>
            {
                Assert.Equal(store.TenantId == 0 ? "MAIN" : "TENANT", row.Scope);
                Assert.Equal(64, row.Checksum.Length);
            });
            Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store));
            Assert.Equal(history.Select(x => x.Id).Order(), store.Rows<SchemaMigration>().Select(x => x.Id).ToList().Order());
        }
    }

    private record Migration(string Version, string Definition, Action Execute) : ISchemaMigration
    {
        public string Name => Version;
        public void Apply(Store store) => Execute();
    }

    private Store TemporarySchemaStore(ISchemaPlan? plan = null, long tenantId = 0) => new Store(new SqlSugar.ConnectionConfig {
            DbType = host.UseMySql ? SqlSugar.DbType.MySql : SqlSugar.DbType.Sqlite, ConfigId = Guid.NewGuid().ToString("N"),
            ConnectionString = host.UseMySql ? host.NewDatabase() : $"Data Source={Path.Combine(host.Root, Guid.NewGuid() + ".db")};Pooling=False",
            InitKeyType = SqlSugar.InitKeyType.Attribute, IsAutoCloseConnection = true
        }, tenantId, plan);

    // 账本必须保留连续前缀。回放某次升级时，后续步骤也要按实际启动顺序重新执行。
    private static int ResetMigrationsFrom(Store store, string first)
    {
        var versions = store.Rows<SchemaMigration>().Select(m => m.Version).ToList()
            .Where(version => string.CompareOrdinal(version, first) >= 0).ToArray();
        Assert.Contains(first, versions);
        Assert.Equal(versions.Length, store.Db.Deleteable<SchemaMigration>()
            .Where(m => versions.Contains(m.Version)).ExecuteCommand());
        return versions.Length;
    }

    private static void ReplayMigrationsFrom(Store store, string first)
    {
        var count = ResetMigrationsFrom(store, first);
        Assert.Equal(count, SchemaMigrationRunner.For(store).Run(store));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(420L)]
    public void CaptchaModeUpgradeOnlyChangesUntouchedDefaults(long tenantId)
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>(), tenantId);
        store.InitializeTables();
        var mode = store.Add(new Parameter { Code = "captcha.mode", BuiltIn = true, DefaultValue = "SLIDE" });
        ReplayMigrationsFrom(store, "20261227_001");
        var current = store.Get<Parameter>(mode.Id);
        Assert.Equal(("ARITHMETIC", 1), (current.DefaultValue, current.Version));

        current.DefaultValue = "SLIDE";
        store.Save(current, current.Version);
        Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store));
        Assert.Equal("SLIDE", store.Get<Parameter>(mode.Id).DefaultValue);
    }

    [Fact]
    public void CaptchaModeUpgradePreservesExplicitChoicesAcrossSharedTenants()
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>());
        store.InitializeTables();
        var previous = store.Rows<SchemaMigration>().Single(m => m.Version == "20261223_003").AppliedAt;
        Parameter Snapshot(long id, string value, int version) => new()
        {
            Id = id, TenantId = id, Code = "captcha.mode", BuiltIn = true, DefaultValue = value, Version = version,
            CreatedAt = previous.AddDays(-1), UpdatedAt = previous.AddDays(-1)
        };
        var edited = Snapshot(3, "SLIDE", 1);
        edited.UpdatedAt = previous.AddHours(1);
        var custom = Snapshot(4, "SLIDE", 0);
        custom.BuiltIn = false;
        var removed = Snapshot(5, "SLIDE", 0);
        removed.IsDeleted = true;
        var selected = Snapshot(6, "SLIDE", 1);
        selected.CreatedAt = selected.UpdatedAt = previous.AddDays(1);
        // 旧 LOCAL 升级只修改值与版本，未触碰创建或更新信息。
        var rows = new[] { Snapshot(1, "SLIDE", 0), Snapshot(2, "SLIDE", 1), edited, custom, removed, selected,
            Snapshot(7, "ANIMATED", 0), Snapshot(8, "TURNSTILE", 1), Snapshot(9, "ARITHMETIC", 0) };
        store.Db.Insertable(rows).ExecuteCommand();
        ReplayMigrationsFrom(store, "20261227_001");
        var actual = store.Rows<Parameter>().ClearFilter().ToList().ToDictionary(row => row.Id);
        foreach (var row in rows)
        {
            var expected = row.Id is 1 or 2 ? ("ARITHMETIC", row.Version + 1) : (row.DefaultValue, row.Version);
            Assert.Equal(expected, (actual[row.Id].DefaultValue, actual[row.Id].Version));
        }
    }

    [Fact]
    public void AccountDirectoryMigrationPreservesExistingUsersAndIsRepeatable()
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>());
        store.InitializeTables();
        var account = store.Add(new User { Account = "before", RealName = "Before", LanguageCode = "en-US", Status = 1, SortNo = 0 });
        // 在独立测试库内还原升级前的列和迁移账本。
        string[] added = ["job_num", "manager_user_id", "join_date", "sort_no", "remark"];
        foreach (var column in added)
            store.Db.Ado.ExecuteCommand($"ALTER TABLE sys_user DROP COLUMN {column}");
        string[] clientColumns = ["browser", "operating_system", "ip_region", "is_intranet"];
        foreach (var column in clientColumns)
            store.Db.Ado.ExecuteCommand($"ALTER TABLE sys_audit_log DROP COLUMN {column}");
        store.Db.Ado.ExecuteCommand("ALTER TABLE sys_tenant DROP COLUMN login_background");
        var mode = store.Add(new Parameter { Code = "captcha.mode", BuiltIn = true, DefaultValue = "LOCAL" });
        ReplayMigrationsFrom(store, "20261222_001");
        var background = store.Db.DbMaintenance.GetColumnInfosByTableName("sys_tenant", false)
            .Single(info => info.DbColumnName == "login_background");
        Assert.True(background.IsNullable);
        if (host.UseMySql) Assert.Equal(512, background.Length);
        Assert.Equal("ARITHMETIC", store.Get<Parameter>(mode.Id).DefaultValue);
        var audit = store.Db.DbMaintenance.GetColumnInfosByTableName("sys_audit_log", false);
        Assert.All(clientColumns, column => Assert.Contains(audit, info => info.DbColumnName == column && info.IsNullable));
        Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store));
        var columns = store.Db.DbMaintenance.GetColumnInfosByTableName("sys_user", false).Select(c => c.DbColumnName).ToArray();
        Assert.All(added, column => Assert.Contains(column, columns));
        Assert.DoesNotContain("manager_name", columns);
        var row = store.Get<User>(account.Id);
        Assert.Equal(("before", "Before", "en-US"), (row.Account, row.RealName, row.LanguageCode));
        Assert.Null(row.ManagerUserId);
        Assert.Null(row.JoinDate);
    }

    [Fact]
    public void WorkspaceMigrationPreservesExistingRowsAndRunsOnce()
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>());
        store.InitializeTables();
        var old = store.Add(new UserPreference { UserId = 17, Theme = "sky", SidebarCollapsed = true });
        var home = store.Add(new Menu { Code = "home", RoutePath = "/home", BuiltIn = true, Title = "My dashboard" });
        var custom = store.Add(new Menu { Code = "custom", RoutePath = "/home", Title = "Custom" });
        foreach (var column in new[] { "layout_mode", "dark_sidebar", "tab_style", "content_width", "table_density" })
            store.Db.Ado.ExecuteCommand($"ALTER TABLE sys_user_preference DROP COLUMN {column}");
        foreach (var column in new[] { "keep_alive", "affix_tab" })
            store.Db.Ado.ExecuteCommand($"ALTER TABLE sys_menu DROP COLUMN {column}");
        var form = store.Add(new FormSchema { Code = "saved", Name = "Saved draft", SchemaJson = "[]", Status = 1 });
        store.Db.Ado.ExecuteCommand("ALTER TABLE sys_form_schema DROP COLUMN published_schema_json");
        ReplayMigrationsFrom(store, "20261224_001");
        var migratedForm = store.Get<FormSchema>(form.Id);
        Assert.Equal("[]", migratedForm.SchemaJson);
        Assert.Null(migratedForm.PublishedSchemaJson);
        var preferences = store.Get<UserPreference>(old.Id);
        Assert.Equal(("sky", true), (preferences.Theme, preferences.SidebarCollapsed));
        Assert.Null(preferences.LayoutMode);
        Assert.Null(preferences.DarkSidebar);
        Assert.Null(preferences.TabStyle);
        Assert.Null(preferences.ContentWidth);
        Assert.Null(preferences.TableDensity);
        var migrated = store.Get<Menu>(home.Id);
        Assert.Equal("My dashboard", migrated.Title);
        Assert.True(migrated.KeepAlive && migrated.AffixTab);
        var untouched = store.Get<Menu>(custom.Id);
        Assert.False(untouched.KeepAlive || untouched.AffixTab);
        migrated.AffixTab = false;
        store.Save(migrated, migrated.Version);
        Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store));
        Assert.False(store.Get<Menu>(home.Id).AffixTab);
    }

    [Fact]
    public void IconLibrarySeedAddsOnlyTheMissingMenuOnRestart()
    {
        using var store = TemporarySchemaStore();
        store.InitializeModels([typeof(Menu)]);
        var root = store.Add(new Menu { Code = "devtools", BuiltIn = true, MenuType = "GROUP", Scope = "COMMON",
            Status = 1, Visible = true, Title = "My tools", SortNo = 33 });
        var form = store.Add(new Menu { Code = "form-builder", ParentId = root.Id, BuiltIn = true, MenuType = "ROUTE",
            Scope = "COMMON", Status = 1, Visible = true, Title = "My forms", RoutePath = "/devtools/form-builder", SortNo = 35 });
        MenuSeed.Apply(store);
        var icon = store.Rows<Menu>().Single(m => m.Code == "icon-library");
        Assert.Equal(root.Id, icon.ParentId);
        Assert.True(icon.BuiltIn && icon.Visible && icon.SortNo > form.SortNo);
        Assert.Equal(("COMMON", "ROUTE", "ops.view", "/devtools/icons", "Picture", "devtools.icons.title", 1),
            (icon.Scope, icon.MenuType, icon.PermissionCode, icon.RoutePath, icon.Icon, icon.TitleKey, icon.Status));
        MenuSeed.Apply(store);
        Assert.Equal(icon.Id, store.Rows<Menu>().Single(m => m.Code == "icon-library").Id);
        Assert.Equal("My tools", store.Get<Menu>(root.Id).Title);
        var retained = store.Get<Menu>(form.Id);
        Assert.Equal(("My forms", 35, form.Version), (retained.Title, retained.SortNo, retained.Version));
    }

    [Fact]
    public void MigrationStopsOnDriftAndResumesAfterFailure()
    {
        using var store = TemporarySchemaStore();
        var calls = new List<int>();
        var first = new Migration("001", "first", () => calls.Add(1));
        var second = new Migration("002", "second", () => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() => new SchemaMigrationRunner([second, first]).Run(store));
        Assert.Equal(1, store.Rows<SchemaMigration>().Count());
        Assert.Throws<Fault>(() => new SchemaMigrationRunner([first, first]).Run(store));
        Assert.Throws<Fault>(() => new SchemaMigrationRunner([first with { Definition = "changed" }]).Run(store));
        Assert.Equal(1, new SchemaMigrationRunner([first, second with { Execute = () => calls.Add(2) }]).Run(store));
        Assert.Equal(new[] { 1, 2 }, calls);
    }

    private static void AssertModuleLayout(Store main)
    {
        var rows = main.Rows<Menu>().Where(m => m.BuiltIn).ToList();
        var roots = rows.Where(m => m.ParentId == 0 && m.MenuType == "GROUP").OrderBy(m => m.SortNo).ToList();
        Assert.Equal(new[] { "平台运营", "组织与权限", "系统配置", "文件与存储", "审计与运维", "开放接口", "开发工具", "协作办理", "报表与打印", "OA 审批" },
            roots.Select(m => m.Title));
        Assert.Equal(new[] { "/account", "/home" },
            rows.Where(m => m.ParentId == 0 && m.MenuType == "ROUTE").Select(m => m.RoutePath).Order());
        string[][] paths =
        [
            ["/tenants", "/tenant-packages"],
            ["/orgs", "/positions", "/roles", "/users"],
            ["/menus", "/dicts", "/languages", "/lang-texts", "/auth-providers", "/regions", "/site-settings", "/parameters"],
            ["/storage-configs", "/files"],
            ["/audit-logs", "/runtime-logs", "/ops-monitor", "/ops-tasks", "/online-users", "/cache-monitor", "/interface-docs"],
            ["/open-api/apps", "/open-api/calls"],
            ["/devtools/codegen", "/devtools/form-builder", "/devtools/icons"],
            ["/notices", "/messages", "/notification-rules"],
            ["/report-datasets", "/reports", "/print-templates"],
            ["/oa/start", "/oa/instances", "/oa/tasks", "/oa/definitions"]
        ];
        foreach (var (index, root) in roots.Index())
            Assert.Equal(paths[index].Order(), rows.Where(m => m.ParentId == root.Id).Select(m => m.RoutePath).Order());
        Assert.All(rows.Where(m => m.MenuType == "BUTTON"), b =>
            Assert.Contains(rows, m => m.Id == b.ParentId && m.MenuType == "ROUTE"));
        MenuSeed.Apply(main);
        Assert.Equal(rows.OrderBy(m => m.Id).Select(m => (m.Id, m.Version)),
            main.Rows<Menu>().Where(m => m.BuiltIn).ToList().OrderBy(m => m.Id).Select(m => (m.Id, m.Version)));
    }
}
