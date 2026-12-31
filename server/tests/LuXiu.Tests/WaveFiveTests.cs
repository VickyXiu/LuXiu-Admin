using System.IO.Compression;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

public partial class ApiTests
{
    private static void AssertGeneratedPage(JsonArray files, string category)
    {
        var pages = files.Where(f => f!["path"]!.ToString().StartsWith("web/", StringComparison.Ordinal)).ToArray();
        var vue = Assert.Single(pages, f => f!["path"]!.ToString().EndsWith(".vue", StringComparison.Ordinal))!["content"]!.ToString();
        foreach (var file in pages)
            Assert.DoesNotMatch(@"(?i)element-plus|</?el-|['""]el-", file!["content"]!.ToString());
        foreach (var part in new[] { "from 'tdesign-vue-next'", "from 'tdesign-icons-vue-next'", "<t-dialog", "<t-form",
            "<t-button", "gap-1", "<template #icon>", "<t-input ", "<t-select ", "<t-tree-select ", "<t-input-number ",
            "<t-textarea ", "<t-date-picker ", "<t-switch ", "<t-upload ", "<TiptapEditor ", "<ListPagination ",
            "watch(() => props.command", "emit('save'", "min-h-0", "overflow-auto" })
            Assert.Contains(part, vue);
        Assert.Contains("{{ t('common.add') }}", vue);
        Assert.Contains("{{ display(listFields[colIndex], row.value) }}", vue);
        Assert.DoesNotContain("{{ if ", vue);
        Assert.DoesNotContain("{%{", vue);
        Assert.DoesNotContain("\"prop\":\"id\"", vue);
        Assert.DoesNotContain("\"prop\":\"tenantId\"", vue);
        if (category == "TREE")
        {
            Assert.Contains("<t-enhanced-table", vue);
            Assert.Contains("const keyField = 'id'", vue);
            Assert.Contains("const parentField = 'parentId'", vue);
            Assert.Contains("treeChoices(props.rows)", vue);
            Assert.Contains("\"prop\":\"displayLabel\"", vue);
            Assert.Contains("\"controlType\":\"TreeSelector\"", vue);
        }
        else Assert.Contains("<t-table ", vue);
        if (category == "SUB")
        {
            Assert.Contains("detailRows.push(detailRow({}))", vue);
            Assert.Contains("detailRows.splice(rowIndex, 1)", vue);
            Assert.Contains("command.details.map(detailRow)", vue);
            Assert.Contains("details: detailRows.value.map", vue);
            Assert.Contains("\"prop\":\"account\"", vue);
            Assert.DoesNotContain("\"prop\":\"orgId\"", vue);
            Assert.DoesNotContain("passwordHash", vue);
        }
        else Assert.DoesNotContain("detailRows", vue);
        // 按需导出真实生成产物，供离线 Vue 编译与类型检查复用。
        if (Environment.GetEnvironmentVariable("LUXIU_CODEGEN_OUTPUT") is { Length: > 0 } directory)
        {
            File.WriteAllText(Path.Combine(directory, category + "Page.vue"), vue);
            var backend = Directory.CreateDirectory(Path.Combine(directory, category));
            foreach (var file in files.Where(f => f!["path"]!.ToString().EndsWith(".cs", StringComparison.Ordinal)))
                File.WriteAllText(Path.Combine(backend.FullName, Path.GetFileName(file!["path"]!.ToString())), file["content"]!.ToString());
        }
    }

    [Fact]
    public async Task WaveFiveImportedTablesKeepEditsProtectRelationsAndMatchZipBytes()
    {
        await Login();
        const string root = "devtools/codegen/";
        Assert.True((await Call(root + "status"))["enabled"]!.GetValue<bool>());
        var org = await Call(root + "tables/import", new { moduleName = "office", templateCategory = "CRUD", tableName = "sys_org" }, 201);
        var child = await Call(root + "tables/import", new { moduleName = "office", templateCategory = "CRUD", tableName = "sys_user" }, 201);
        string path = root + "tables/" + Id(org);
        string linked = root + "tables/" + Id(child);
        Assert.DoesNotContain((await Call(root + "db-tables")).AsArray(), r => r!["tableName"]!.ToString() == "sys_org");
        await Call(root + "tables/import", new { moduleName = "office", templateCategory = "CRUD", tableName = "sys_org" }, 409);
        var input = org["config"]!;
        input["templateCategory"] = "TREE";
        input["treeCodeColumn"] = "id";
        input["treeParentCodeColumn"] = "id";
        input["treeNameColumn"] = "name";
        input["version"] = Number(org, "version");
        await Call(path, input, 400, "PUT");
        input["treeParentCodeColumn"] = "parent_id";
        input["columns"]!.AsArray().Single(x => x!["columnName"]!.ToString() == "name")!["propertyName"] = "DisplayLabel";
        var tree = await Call(path, input, method: "PUT");
        await Call(path, input, 409, "PUT");
        var synced = await Call(path + "/sync?version=" + Number(tree, "version"), new { });
        Assert.Contains("DisplayLabel", (await Call(path))["table"]!["config"]!.ToString());
        async Task CheckZip(string category, string expected)
        {
            var preview = (await Call(path + "/preview"))["files"]!.AsArray();
            AssertGeneratedPage(preview, category);
            Assert.Contains(preview, f => f!["path"]!.ToString().EndsWith("Repository.cs"));
            var menu = preview.Single(f => f!["path"]!.ToString().EndsWith(".menu.json"))!["content"]!.ToString();
            Assert.False(System.Text.Json.Nodes.JsonNode.Parse(menu)!["superAdminOnly"]!.GetValue<bool>());
            Assert.Contains(expected, preview[1]!["content"]!.ToString());
            var bytes = await api.GetByteArrayAsync(path + "/download");
            using var zip = new ZipArchive(new MemoryStream(bytes));
            Assert.Equal(preview.Count, zip.Entries.Count);
            foreach (var f in preview)
            {
                using var stream = zip.GetEntry(f!["path"]!.ToString())!.Open();
                using var content = new MemoryStream();
                await stream.CopyToAsync(content);
                Assert.Equal(Encoding.UTF8.GetBytes(f["content"]!.ToString()), content.ToArray());
            }
        }
        await CheckZip("TREE", "ValidateTree");
        input["templateCategory"] = "SUB";
        input["subTableName"] = "sys_user";
        input["subTableFkName"] = "org_id";
        input["version"] = Number(synced, "version");
        await Call(path, input, method: "PUT");
        await Call(linked, status: 409, method: "DELETE");
        await CheckZip("SUB", "store.Atomic");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await api.DeleteAsync(path)).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await api.DeleteAsync(linked)).StatusCode);
    }

    [Fact]
    public async Task WaveFiveScheduleAndOnceOnlyReplay()
    {
        await Login();
        var task = (await Call("ops/tasks?keyword=log_replay"))["items"]![0]!;
        var path = "ops/tasks/" + Id(task);
        int version = Number(task, "version");
        await Call(path + "/schedule", new { version, cronExpression = "invalid", misfirePolicy = "SKIP" }, 400, "PUT");
        var input = new { version, cronExpression = "0 */10 * * * *", misfirePolicy = "SKIP", remark = "daily" };
        var changed = await Call(path + "/schedule", input, method: "PUT");
        Assert.NotNull(changed["nextRunAt"]);
        var entries = (await Call("audit/logs?action=SCHEDULE&logType=OPERATION"))["items"]!.AsArray();
        Assert.Contains(entries, entry => entry!["changesJson"]?.ToString().Contains("cronExpression") == true);
        await Call(path + "/schedule", input, 409, "PUT");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var record = new ScheduledTaskLog { TenantId = Store.System, Id = Yitter.IdGenerator.YitIdHelper.NextId(), TaskId = long.Parse(Id(task)),
            TaskCode = "log_replay", TriggerType = "SCHEDULED", NodeId = OperationsService.Node, StartedAt = DateTime.UtcNow,
            FinishedAt = DateTime.UtcNow, Status = "FAILED", TraceId = Guid.NewGuid().ToString("N") };
        db.Main.Db.Insertable(record).ExecuteCommand();
        string log = path + "/logs/" + record.Id;
        Assert.Equal("FAILED", (await Call(log))["status"]!.ToString());
        await Call(log + "/retry", new { });
        await Call(log + "/retry", new { }, 409);
        var second = (await Call(log))["retriedById"]!.ToString();
        Assert.NotEmpty((await Call(path + "/logs/" + second + "/replay")).AsArray());
        var current = (await Call("ops/tasks?keyword=log_replay"))["items"]![0]!;
        var disabled = await Call(path + "/status", new { status = 3, version = Number(current, "version") }, method: "PUT");
        await Call(path + "/trigger", new { }, 409);
        await Call(path + "/status", new { status = 1, version = Number(disabled, "version") }, method: "PUT");
        await Call(path + "/schedule", new { version = Number(disabled, "version") + 1,
            cronExpression = "0 * * * * *", misfirePolicy = "FIRE_ONCE" }, method: "PUT");
    }

    [Fact]
    public async Task WaveFiveMonitorMetadataAndCacheIsolation()
    {
        foreach (var path in new[] { "/health/live", "/health/ready" })
            Assert.True((await api.GetAsync(path)).IsSuccessStatusCode);
        await Login();
        Assert.NotEmpty((await Call("operations/schema/tables?keyword=sys_user")).AsArray());
        await Call("ops/performance");
        var pulse = (await Call("ops/tasks?keyword=notice_presence"))["items"]![0]!;
        await Call("ops/tasks/" + Id(pulse) + "/trigger", new { });
        var instance = await Call("ops/instances/" + OperationsService.Node);
        Assert.Contains(instance["taskIds"]!.AsArray(), id => id!.ToString() == Id(pulse));
        var taskSummary = instance["tasks"]!.AsArray().Single(t => t!["taskId"]!.ToString() == Id(pulse))!;
        Assert.Equal(pulse["name"]!.ToString(), taskSummary["taskName"]!.ToString());
        var sessions = (await Call("ops/online-users?tenantId=" + Store.System))["items"]!.AsArray();
        var current = sessions.First(x => x!["isCurrent"]!.GetValue<bool>())!;
        Assert.Equal(current["userId"]!.ToString(), (await Call("ops/online-users/" + current["sid"]))["userId"]!.ToString());
        Assert.NotEmpty(await api.GetByteArrayAsync("ops/interface-docs/export"));
        await Call("audit/archive-settings/limits");
        var summary = await Call("ops/cache/summary");
        Assert.InRange(summary["commandStats"]!.AsArray().Count, 0, 13);
        await Call("dicts/all");
        var redis = host.Services.GetService<IConnectionMultiplexer>()?.GetDatabase();
        if (redis == null)
        {
            Assert.NotEmpty((await Call("ops/cache/keys?groupCode=dictionary"))["items"]!.AsArray());
            return;
        }
        Assert.NotEmpty(summary["commandStats"]!.AsArray());
        var stats = host.Services.GetRequiredKeyedService<IConnectionMultiplexer>("redis-stats");
        Assert.NotSame(redis.Multiplexer, stats);
        Assert.Throws<RedisCommandException>(() => stats.GetDatabase().StringGet("probe"));
        string key = host.RedisNamespace + ":" + Store.System + ":dict:WaveProbe";
        redis.StringSet(key, "confidential", TimeSpan.FromMinutes(2));
        var item = (await Call("ops/cache/keys?groupCode=dictionary&keyword=WaveProbe"))["items"]![0]!;
        var link = "ops/cache/keys/" + Id(item);
        Assert.Equal("******", (await Call(link))["maskedValue"]!.ToString());
        await Call(link, method: "DELETE");
        Assert.False(redis.KeyExists(key));
        var session = (await Call("ops/cache/keys?groupCode=session"))["items"]![0]!;
        await Call("ops/cache/keys/" + Id(session), status: 400, method: "DELETE");
        await Call("auth/me");
    }

    [Fact]
    public async Task WaveFiveDisclosuresAreAuditedAndTenantScoped()
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var row = new AuditLog { Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = Store.System,
            Ip = "192.0.2.22", CreatedAt = DateTime.UtcNow.AddDays(-4000), LogType = "OPERATION",
            TraceId = Guid.NewGuid().ToString("N"), Action = "REVIEW", StatusCode = 200 };
        db.Main.Db.Insertable(row).ExecuteCommand();
        var path = "audit/logs/" + row.Id;
        Assert.Equal("192.0.*.*", (await Call(path))["ip"]!.ToString());
        Assert.Equal(row.Ip, (await Call(path + "/ip", new { }))["ip"]!.ToString());
        Assert.True(db.Main.Rows<AuditLog>().Any(x => x.RequestPath == "/api/v1/" + path + "/ip"));
        await Call("audit/archive-settings/run", new { });
        Assert.Equal("ARCHIVE", (await Call(path))["source"]!.ToString());
        Assert.Contains("REVIEW", (await Call("audit/correlations/" + row.TraceId + "?source=ARCHIVE")).ToString());
        var tenant = Id(await NewOwner(2));
        await Call("audit/logs/" + row.Id, status: 404);
        var logs = (await Call("audit/logs?source=ALL"))["items"]!.AsArray();
        Assert.NotEmpty(logs);
        Assert.All(logs, x => Assert.Equal(tenant, x!["tenantId"]!.ToString()));
        await Call("tenants", status: 403);
    }

    [Fact]
    public async Task WaveFiveArchivedCallsTaskReplayFiltersAndExport()
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<Database>();
        var main = database.Main;
        var tenant = await CreateTenant(2, host.Password);
        var store = database.For(main.Get<Tenant>(long.Parse(Id(tenant))));
        var trace = Guid.NewGuid().ToString("N");
        var old = DateTime.UtcNow.AddDays(-4000);
        var task = main.Rows<ScheduledTask>().First(t => t.Code == ScheduledTaskSeed.Replay);
        var log = new ScheduledTaskLog { TenantId = Store.System, Id = Yitter.IdGenerator.YitIdHelper.NextId(), TaskId = task.Id,
            TaskCode = task.Code, TriggerType = "SCHEDULED", NodeId = OperationsService.Node, StartedAt = old,
            FinishedAt = old, Status = "FAILED", TraceId = trace };
        main.Db.Insertable(log).ExecuteCommand();
        var call = store.Add(new OpenApiCallLog { TraceId = trace, CalledAt = old, Ip = "192.0.2.55", StatusCode = 200 });
        main.Db.Insertable(new AuditLog { Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = Store.System,
            CreatedAt = old, Ip = call.Ip, LogType = "RUNTIME", TraceId = trace, Action = "=REVIEW", StatusCode = 500,
            InstanceId = OperationsService.Node, ExceptionType = "ApplicationException" }).ExecuteCommand();
        var archived = await Call("audit/archive-settings/run", new { });
        Assert.True(Number(archived, "taskCount") >= 1);
        Assert.True(store.Rows<OpenApiCallLog>().Any(x => x.Id == call.Id));
        await Switch(Id(tenant));
        Assert.True(Number(await Call("audit/archive-settings/run", new { }), "openApiCount") >= 1);
        Assert.Single((await Call("audit/correlations/" + trace + "?source=ARCHIVE"))["calls"]!.AsArray());
        await Switch(Store.System.ToString());
        Assert.False(store.Rows<OpenApiCallLog>().Any(x => x.Id == call.Id));
        var trail = await Call("audit/correlations/" + trace + "?source=ARCHIVE");
        var archivedTask = Assert.Single(trail["tasks"]!.AsArray())!;
        Assert.Empty(trail["calls"]!.AsArray());
        var archivedLog = Assert.Single(trail["groups"]!["RUNTIME"]!.AsArray())!;
        var systemName = database.Workspace(Store.System).Name;
        Assert.Equal(systemName, archivedLog["tenantName"]?.ToString());
        Assert.Equal(systemName, (await Call("audit/logs/" + Id(archivedLog)))["tenantName"]?.ToString());
        Assert.DoesNotContain(call.Ip, trail.ToString());
        var filter = "source=ARCHIVE&exceptionType=ApplicationException&traceId=" + trace;
        Assert.Equal(1, Number(await Call("audit/runtime-logs?" + filter), "total"));
        foreach (var fullIp in new[] { false, true })
        {
            using var export = await api.PostAsJsonAsync("audit/logs/export?format=csv", new { traceId = trace, fullIp, source = "ARCHIVE" });
            export.EnsureSuccessStatusCode();
            var csv = await export.Content.ReadAsStringAsync();
            Assert.Equal(fullIp, csv.Contains(call.Ip));
            Assert.Contains(systemName, csv);
            Assert.Contains("'=REVIEW", csv);
        }
        var history = "ops/tasks/" + task.Id + "/logs";
        Assert.Equal(systemName, archivedTask["tenantName"]?.ToString());
        foreach (var source in new[] { "ARCHIVE", "ALL" })
        {
            var page = await Call($"{history}?source={source}&keyword={trace}");
            Assert.Equal(systemName, Assert.Single(page["items"]!.AsArray())!["tenantName"]?.ToString());
        }
        Assert.Equal(systemName, (await Call($"{history}/{log.Id}"))["tenantName"]?.ToString());
        await Call(history + "/" + log.Id + "/retry", new { });
        await Call(history + "/" + log.Id + "/retry", new { }, 409);
    }

    [Fact]
    public async Task WaveFiveAuditReaderCannotDiscloseByExportOrDetail()
    {
        var tenantId = Id(await NewOwner());
        string roleId = Id(await Call("roles", new { sortNo = 0, status = 1, code = "reviewer", name = "Reviewer", dataScope = 1,
            permissionCodes = new[] { "audit.view" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "reviewer", realName = "Reviewer", roleIds = new[] { roleId },
            initialPassword = host.Password }, 201);
        Token(await Call("auth/login", new { tenantId, account = "reviewer", password = host.Password }));
        var logs = (await Call("audit/logs"))["items"]!.AsArray();
        string path = "audit/logs/" + Id(logs.First()!);
        await Call(path);
        await Call(path + "/ip", new { }, 403);
        await Call("audit/logs/export", new { fullIp = true }, 403);
        await Call("exports/audit-logs", new { fullIp = true }, 403);
    }

    [Fact]
    public async Task WaveFiveIncrementalSyncDetectsNewPhysicalColumn()
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        const string tableName = "wave_generator_inventory";
        main.Db.Ado.ExecuteCommand("CREATE TABLE wave_generator_inventory (id BIGINT NOT NULL PRIMARY KEY, code VARCHAR(40))");
        try
        {
            var row = await Call("devtools/codegen/tables/import", new { moduleName = "office", templateCategory = "CRUD", tableName }, 201);
            var path = "devtools/codegen/tables/" + Id(row);
            Assert.Equal(2, row["config"]!["columns"]!.AsArray().Count);
            main.Db.Ado.ExecuteCommand("ALTER TABLE wave_generator_inventory ADD description VARCHAR(120)");
            var updated = await Call(path + "/sync", new { });
            Assert.Equal(3, updated["config"]!["columns"]!.AsArray().Count);
            Assert.Contains("Description", updated["config"]!.ToString());
            var files = (await Call(path + "/preview"))["files"]!.AsArray();
            AssertGeneratedPage(files, "CRUD");
            Assert.Contains("EntityBaseId", files[0]!["content"]!.ToString());
            Assert.Equal(System.Net.HttpStatusCode.NoContent, (await api.DeleteAsync(path)).StatusCode);
            Assert.True(main.Db.DbMaintenance.IsAnyTable(tableName, false));
        }
        finally { main.Db.Ado.ExecuteCommand("DROP TABLE wave_generator_inventory"); }
    }
}
