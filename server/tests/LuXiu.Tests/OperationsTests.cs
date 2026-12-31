using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BlankArchiveTimeKeepsBothDailyTimeAndCustomSchedule(int kind)
    {
        await NewOwner(kind);
        const string path = "audit/archive-settings";
        async Task<JsonNode> ArchiveTask() =>
            (await Call("ops/tasks?keyword=log_archive"))["items"]!.AsArray().Single(t => t!["code"]!.ToString() == "log_archive")!;

        var policy = await Call(path);
        policy["runAt"] = "03:17";
        policy = await Call(path, policy, method: "PUT");
        var daily = await ArchiveTask();
        Assert.Equal("0 17 3 * * *", daily["cronExpression"]!.ToString());
        policy["runAt"] = " ";
        var retained = await Call(path, policy, method: "PUT");
        Assert.Equal("03:17", retained["runAt"]!.ToString());
        Assert.Equal(Number(daily, "version"), Number(await ArchiveTask(), "version"));

        const string cron = "0 */15 * * * *";
        var custom = await Call($"ops/tasks/{Id(daily)}/schedule", new
        {
            version = Number(daily, "version"), cronExpression = cron, misfirePolicy = "SKIP"
        }, method: "PUT");
        policy = await Call(path);
        Assert.Null(policy["runAt"]);
        foreach (var blank in new string?[] { null, "", "  " })
        {
            var days = Number(policy, "auditRetentionDays") + 1;
            policy["auditRetentionDays"] = days;
            policy["runAt"] = blank;
            policy = await Call(path, policy, method: "PUT");
            Assert.Null(policy["runAt"]);
            Assert.Equal(days, Number(policy, "auditRetentionDays"));
        }
        policy.AsObject().Remove("runAt");
        policy = await Call(path, policy, method: "PUT");
        Assert.Null(policy["runAt"]);
        foreach (var invalid in new[] { "24:00", "9:15", "03:60" })
        {
            policy["runAt"] = invalid;
            Assert.Equal(ErrorCodes.ArchiveInvalid, (await Call(path, policy, 400, "PUT"))["code"]!.ToString());
        }
        Assert.Null((await Call(path))["runAt"]);
        var unchanged = await ArchiveTask();
        Assert.Equal(cron, unchanged["cronExpression"]!.ToString());
        Assert.Equal(Number(custom, "version"), Number(unchanged, "version"));
        Assert.Equal(custom["nextRunAt"]?.ToString(), unchanged["nextRunAt"]?.ToString());
    }

    [Fact]
    public async Task GeneratorUsesCurrentOrganizationAndAccountDescriptions()
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var meta = scope.ServiceProvider.GetRequiredService<Database>().Main.Db.DbMaintenance;
        // 已有库的物理注释不会随着 XML 文档变化；导入选择器仍应读到当前说明。
        var prior = meta.GetTableInfoList(false).Single(t => t.Name == "sys_role_org").Description;
        System.Text.Json.Nodes.JsonArray tables;
        try
        {
            if (host.UseMySql) meta.AddTableRemark("sys_role_org", "Old table description");
            tables = (await Call("devtools/codegen/db-tables?keyword=sys_")).AsArray();
        }
        finally
        {
            if (host.UseMySql) meta.AddTableRemark("sys_role_org", prior);
        }

        void Check(string name, string description, string column, string label)
        {
            var table = tables.Single(t => t!["tableName"]!.ToString() == name)!;
            Assert.Equal(description, table["tableComment"]!.ToString());
            var field = table["columns"]!.AsArray().Single(c => c!["columnName"]!.ToString() == column)!;
            Assert.Equal(label, field["columnComment"]!.ToString());
        }
        Check("sys_role_org", "角色自定义数据范围内的组织。", "org_id", "组织标识。");
        Check("sys_user_org", "账号附属组织，主组织由账号表维护。", "user_id", "账号标识。");
        Check("sys_user_position", "账号兼岗，主岗位由账号表维护。", "user_id", "账号标识。");
        Check("sys_role_menu", "角色与授权菜单的关联。", "org_ids", "指定的组织集合。");
    }

    [Theory]
    [InlineData(ScheduledTaskSeed.Presence, 1)]
    [InlineData(ScheduledTaskSeed.Presence, 2)]
    [InlineData(ScheduledTaskSeed.Notices, 1)]
    [InlineData(ScheduledTaskSeed.Notices, 2)]
    public async Task NoticeTasksKeepTheNextCronSecondAcrossStorageAndPolling(string code, int period)
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        using var client = probe.api;
        await probe.Login();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var main = services.GetRequiredService<Database>().Main;
        var origin = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 2 * 2 + 60);
        OperationsService At(DateTimeOffset at) => ActivatorUtilities.CreateInstance<OperationsService>(services, new Future(at));
        main.Db.Updateable<ScheduledTask>().SetColumns(t => t.Status == 2)
            .Where(t => t.Code != code).ExecuteCommand();
        var task = main.Rows<ScheduledTask>().Single(t => t.Code == code);
        task.CronExpression = $"*/{period} * * * * *";
        task.NextRunAt = origin.UtcDateTime;
        main.Save(task, task.Version);

        // 在下一次整秒触发前 100ms 执行，MySQL 的秒精度列不能将开始时间进位到下一次触发。
        var next = origin.AddSeconds(period);
        At(next.AddMilliseconds(-100)).Fire(task.Id, task.Id, task.Version, null, default);
        var first = main.Get<ScheduledTask>(task.Id);
        Assert.Equal(next.UtcDateTime, first.NextRunAt);
        Assert.True(first.LastRunAt < first.NextRunAt, $"last={first.LastRunAt:O}, next={first.NextRunAt:O}");
        Assert.Equal(next.AddSeconds(-1).UtcDateTime, first.LastRunAt);
        var row = Assert.Single((await probe.Call("ops/tasks?keyword=" + task.Code))["items"]!.AsArray())!;
        var entry = Assert.Single((await probe.Call($"ops/tasks/{task.Id}/logs"))["items"]!.AsArray())!;
        Assert.Equal(first.LastRunAt, row["lastRunAt"]!.GetValue<DateTimeOffset>().UtcDateTime);
        Assert.Equal(first.NextRunAt, row["nextRunAt"]!.GetValue<DateTimeOffset>().UtcDateTime);
        Assert.Equal(first.LastRunAt, entry["startedAt"]!.GetValue<DateTimeOffset>().UtcDateTime);

        At(next.AddMilliseconds(-1)).Fire(task.Id, task.Id, task.Version, null, default);
        Assert.Equal(1, main.Rows<ScheduledTaskLog>().Count(l => l.TaskId == task.Id));
        At(next).Fire(task.Id, task.Id, task.Version, null, default);
        Assert.Equal(2, main.Rows<ScheduledTaskLog>().Count(l => l.TaskId == task.Id));
        Assert.Equal(next.UtcDateTime, main.Get<ScheduledTask>(task.Id).LastRunAt);

        var manualNext = next.AddSeconds(period);
        var manual = At(manualNext.AddMilliseconds(-100)).Trigger(task.Id, default);
        var saved = main.Get<ScheduledTask>(task.Id);
        Assert.Equal(manual.NextRunAt, saved.NextRunAt);
        Assert.Equal(manualNext.UtcDateTime, saved.NextRunAt);
        Assert.True(saved.LastRunAt < saved.NextRunAt);
        Assert.Equal(saved.LastRunAt, main.Rows<ScheduledTaskLog>().Single(l => l.TaskId == task.Id && l.TriggerType == "MANUAL").StartedAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TaskExecutionDisplaysItsTenantOnListsDetailsAndTraces(int kind)
    {
        if (kind == 0) await Login();
        var tenantId = kind == 0 ? Store.System : long.Parse(Id(await NewOwner(kind)));
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenant = db.Workspace(tenantId);
        var store = db.For(tenant);
        var task = store.Effective<ScheduledTask>().Single(t => t.Code == ScheduledTaskSeed.Notices);
        var path = $"ops/tasks/{task.Id}/logs";
        var traceId = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        store.Db.Insertable(new ScheduledTaskLog
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = tenantId, TaskId = task.Id, TaskCode = task.Code,
            NodeId = OperationsService.Node, TriggerType = "SCHEDULED", Status = "SUCCESS", TraceId = traceId,
            StartedAt = now, FinishedAt = now
        }).ExecuteCommand();
        var entry = Assert.Single((await Call($"{path}?keyword={traceId}"))["items"]!.AsArray())!;
        Assert.Equal(tenantId.ToString(), entry["tenantId"]!.ToString());
        Assert.Equal(tenant.Name, entry["tenantName"]?.ToString());
        var detail = $"{path}/{Id(entry)}";
        Assert.Equal(tenant.Name, (await Call(detail))["tenantName"]?.ToString());
        var trace = $"audit/correlations/{traceId}";
        Assert.Equal(tenant.Name, Assert.Single((await Call(trace))["tasks"]!.AsArray())!["tenantName"]?.ToString());
        if (kind != 0)
        {
            await Login();
            await Call(detail, status: 404);
            Assert.Empty((await Call(trace))["tasks"]!.AsArray());
        }
    }

    [Fact]
    public void TaskHistoryResolvesTenantNamesOncePerNonEmptyPage()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var main = services.GetRequiredService<Database>().Main;
        var task = main.Rows<ScheduledTask>().Single(t => t.Code == ScheduledTaskSeed.Notices);
        var tenant = services.GetRequiredService<Database>().Workspace(task.TenantId);
        var trace = Guid.NewGuid().ToString("N");
        var rows = Enumerable.Range(0, 12).Select(i => new ScheduledTaskLog
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = tenant.Id, TaskId = task.Id, TaskCode = task.Code,
            TraceId = trace, NodeId = OperationsService.Node, TriggerType = "SCHEDULED", Status = "SUCCESS",
            StartedAt = DateTime.UtcNow.AddSeconds(-i), FinishedAt = DateTime.UtcNow.AddSeconds(-i)
        }).ToList();
        main.Db.Insertable(rows).ExecuteCommand();
        var service = services.GetRequiredService<OperationsService>();
        var query = new ExecutionQuery { Keyword = trace };
        query.ConfigureSize(rows.Count, rows.Count);
        var lookups = 0;
        main.Db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("sys_system_branding", StringComparison.OrdinalIgnoreCase)) lookups++;
        };
        var page = service.Logs(task.Id, query);
        Assert.Equal(rows.Count, page.Items.Count);
        Assert.All(page.Items, log => Assert.Equal(tenant.Name, log.TenantName));
        Assert.Equal(1, lookups);
        query.Page = 2;
        Assert.Empty(service.Logs(task.Id, query).Items);
        Assert.Equal(1, lookups);
    }

    [Fact]
    public void InstanceLocalTasksPublishEachRunWithoutSharingTheNodeSchedule()
    {
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var main = services.GetRequiredService<Database>().Main;
        var start = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60);
        OperationsService At(int seconds) => ActivatorUtilities.CreateInstance<OperationsService>(services, new Future(start.AddSeconds(seconds)));
        main.Db.Updateable<ScheduledTask>().SetColumns(t => t.Status == 2)
            .Where(t => t.Code != ScheduledTaskSeed.Replay && t.Code != ScheduledTaskSeed.Presence).ExecuteCommand();
        var local = main.Rows<ScheduledTask>().ToList().Where(t => t.InstanceLocal).ToArray();
        Assert.Equal(2, local.Length);
        foreach (var task in local)
        {
            task.CronExpression = "60000ms";
            task.NextRunAt = start.UtcDateTime;
            main.Save(task, task.Version);
        }

        void Check(long id, string trigger, int seconds)
        {
            var row = main.Get<ScheduledTask>(id);
            var log = main.Rows<ScheduledTaskLog>().Where(l => l.TaskId == id).OrderByDescending(l => l.StartedAt).First();
            Assert.Equal(trigger, log.TriggerType);
            Assert.Equal("SUCCESS", log.Status);
            Assert.Equal(start.AddSeconds(seconds).UtcDateTime, log.StartedAt);
            Assert.Equal(log.StartedAt, row.LastRunAt);
            Assert.Equal(log.StartedAt.AddMinutes(1), row.NextRunAt);
            Assert.Equal(log.Status, row.LastStatus);
            Assert.Equal(log.DurationMs, row.LastDurationMs);
        }

        foreach (var scheduled in local) At(0).Fire(scheduled.Id, scheduled.Id, scheduled.Version, null, default);
        foreach (var task in local)
        {
            Check(task.Id, "SCHEDULED", 0);
            At(5).Trigger(task.Id, default);
            Check(task.Id, "MANUAL", 5);
            // 另一个实例较晚执行，不能把当前实例的到期时间也推迟。
            var other = main.Get<ScheduledTask>(task.Id);
            other.LastRunAt = start.AddSeconds(15).UtcDateTime;
            other.NextRunAt = start.AddSeconds(75).UtcDateTime;
            main.Db.Updateable(other).ExecuteCommand();
        }
        foreach (var scheduled in local) At(65).Fire(scheduled.Id, scheduled.Id, scheduled.Version, null, default);
        foreach (var scheduled in local) At(66).Fire(scheduled.Id, scheduled.Id, scheduled.Version, null, default);
        foreach (var task in local)
        {
            Check(task.Id, "SCHEDULED", 65);
            Assert.Equal(3, main.Rows<ScheduledTaskLog>().Count(l => l.TaskId == task.Id));
        }

        var replay = local.Single(t => t.Code == ScheduledTaskSeed.Replay);
        Assert.Throws<OperationCanceledException>(() => At(80).Trigger(replay.Id, new CancellationToken(true)));
        var failed = main.Rows<ScheduledTaskLog>().Single(l => l.TaskId == replay.Id && l.Status == "FAILED");
        Assert.Equal(start.AddSeconds(80).UtcDateTime, failed.StartedAt);
        var locks = services.GetRequiredService<IDistributedLock>();
        using (var lease = locks.TryAcquire($"task:{replay.TenantId}:{replay.Code}:{OperationsService.Node}"))
        {
            Assert.NotNull(lease);
            var error = Assert.Throws<Fault>(() => At(90).Trigger(replay.Id, default));
            Assert.Equal(ErrorCodes.TaskRunning, error.Code);
        }
        var summary = main.Get<ScheduledTask>(replay.Id);
        Assert.Equal(failed.StartedAt, summary.LastRunAt);
        Assert.Equal(failed.StartedAt.AddMinutes(1), summary.NextRunAt);
        Assert.Equal("ERROR", summary.LastStatus);
        foreach (var scheduled in local) At(140).Fire(scheduled.Id, scheduled.Id, scheduled.Version, null, default);
        Check(replay.Id, "SCHEDULED", 140);
    }

    [Fact]
    public async Task PhaseFourBOnlineSessionsAndTasks()
    {
        await Login();
        var tenantId = Id(await CreateTenant(2, host.Password));
        var system = api.DefaultRequestHeaders.Authorization;
        var owner = await Call("auth/login", new { account = "owner", tenantId, password = host.Password });
        Token(owner);
        var target = Assert.Single((await Call("ops/online-users"))["items"]!.AsArray())!;
        await Call("ops/tasks");
        await Call("audit/logs");
        await Call("form-schemas");
        await Call("devtools/tables");
        api.DefaultRequestHeaders.Authorization = system;
        var ops = await Call("ops/overview");
        Assert.True(ops["databaseHealthy"]!.GetValue<bool>());
        Assert.True(ops["cacheHealthy"]!.GetValue<bool>());
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") != null)
        {
            Assert.Equal("Redis", ops["cacheMode"]!.ToString());
            Assert.NotNull(ops["redisLatencyMs"]);
        }
        Assert.Contains(".NET 10", ops["dotnetVersion"]!.ToString());
        var online = (await Call("ops/online-users?tenantId=0"))["items"]!.AsArray();
        var current = online.Single(x => x!["isCurrent"]!.GetValue<bool>())!;
        Assert.DoesNotContain("digest", current.ToString());
        foreach (var lang in new[] { "zh-CN", "en-US" })
        {
            Language(lang);
            var error = await Call($"ops/online-users/{current["sid"]}/kick", status: 409, method: "POST");
            Assert.Equal(ErrorCodes.OpsSelfKick, error["code"]!.ToString());
            Assert.Equal(lang == "zh-CN" ? "不能结束当前会话。" : "You cannot end your own session.", error["message"]!.ToString());
        }
        Assert.DoesNotContain((await Call("ops/online-users"))["items"]!.AsArray(), r => r!["sid"]!.ToString() == target["sid"]!.ToString());
        await Call($"ops/online-users/{target["sid"]}/kick", status: 404, method: "POST");
        Token(owner);
        await Call("auth/me");
        await Call("auth/logout", method: "POST");
        api.DefaultRequestHeaders.Authorization = system;
        var tasks = await Call("ops/tasks?pageSize=1");
        Assert.Equal(9, Number(tasks, "total"));
        var path = "ops/tasks/" + Id(Assert.Single(tasks["items"]!.AsArray())!);
        var paused = await Call(path + "/status", new { status = 2 }, method: "PUT");
        Assert.Equal(2, Number(paused, "status"));
        using (var scope = host.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var pausedId = long.Parse(Id(paused));
            sp.GetRequiredService<OperationsService>().Fire(pausedId, pausedId, Number(paused, "version"), null, default);
            var store = sp.GetRequiredService<Database>().Main;
            Assert.Equal(Number(paused, "version"), store.Get<ScheduledTask>(long.Parse(Id(paused))).Version);
        }
        Assert.Equal("USER", paused["updatedByType"]!.ToString());
        var triggered = await Call(path + "/trigger", method: "POST");
        Assert.Equal("SUCCESS", triggered["lastStatus"]!.ToString());
        Assert.Equal("USER", triggered["updatedByType"]!.ToString());
        Assert.Equal(Number(paused, "version"), Number(triggered, "version"));
        await Call(path + "/status", new { status = 1, version = Number(paused, "version") - 1 }, 409, "PUT");
        await Call(path + "/status", new { status = 1 }, method: "PUT");
        await Call("ops/tasks/1/trigger", status: 404, method: "POST");
        var log = (await Call($"audit/logs?operatorAccount={host.SuperAccount}&logType=OPERATION&action=KICK"))["items"]![0]!;
        Assert.Equal(404, Number(log, "statusCode"));
        Assert.True(Number(log, "durationMs") >= 0);
        Assert.Equal(1, Number(await Call("audit/logs?traceId=" + log["traceId"]), "total"));
        Assert.Equal(0, Number(await Call("audit/logs?logType=LOGIN&tenantId=" + tenantId), "total"));
        await Call("audit/logs?logType=OTHER", status: 400);
        await Call("audit/logs?from=2026-01-01&to=2025-01-01", status: 400);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task PhaseFourBAppSecretsAndCallLogCorrelation(int kind)
    {
        await Login();
        var tenantId = Id(await CreateTenant(kind));
        var other = Id(await CreateTenant());
        await Switch(tenantId);
        var endpoint = (await Call("open-api/endpoints"))[0]!;
        var code = endpoint["code"]!.ToString();
        var input = new { status = 1, name = "Orders", allowedScopes = new[] { code }, rateLimitPerMin = 10 };
        await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Orders", allowedScopes = new[] { "unknown" } }, 400);
        var app = await Call("open-api/apps", input, 201);
        var path = "open-api/apps/" + Id(app);
        var secret = app["appSecret"]!.ToString();
        Assert.Equal(code, app["allowedScopes"]![0]!.ToString());
        Assert.True(app["hasSecret"]!.GetValue<bool>());
        Assert.Null(app["appSecretHash"]);
        Assert.Null((await Call(path))["appSecret"]);
        Assert.Null((await Call(path, input, method: "PUT"))["appSecret"]);
        var rotated = (await Call(path + "/rotate-secret?graceMinutes=0", method: "POST"))["appSecret"]!.ToString();
        Assert.NotEqual(secret, rotated);
        Assert.DoesNotContain(rotated, (await Call("open-api/apps?keyword=Orders")).ToString());
        var log = (await Call($"audit/logs?tenantId={tenantId}&action=ROTATE"))["items"]![0]!;
        var trace = log["traceId"]!.ToString();
        var key = app["appKey"]!.ToString();
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            var store = db.For(db.Main.Get<Tenant>(long.Parse(tenantId)));
            var row = store.Get<OpenApiApp>(long.Parse(Id(app)));
            Assert.Empty(row.AppSecretHash);
            Assert.False(string.IsNullOrWhiteSpace(row.EncryptedSecret));
            Assert.DoesNotContain(rotated, row.EncryptedSecret);
            Assert.DoesNotContain(row.EncryptedSecret, (await Call("audit/logs")).ToString());
            store.Add(new OpenApiCallLog { AppKey = key, AppId = row.Id, HttpMethod = "GET", Endpoint = "/orgs",
                StatusCode = 200, TraceId = trace, CalledAt = DateTime.UtcNow });
        }
        var correlation = await Call("audit/correlations/" + trace);
        Assert.Single(correlation["logs"]!.AsArray());
        Assert.Equal(key, Assert.Single(correlation["calls"]!.AsArray())!["appKey"]!.ToString());
        Assert.DoesNotContain(rotated, correlation.ToString());
        await Switch(other);
        await Call(path, status: 404);
        await Call(path + "/rotate-secret?graceMinutes=0", status: 404, method: "POST");
        Assert.Equal(0, Number(await Call("open-api/calls?appKey=" + key), "total"));
        await Switch(tenantId);
        Assert.Equal(1, Number(await Call($"open-api/calls?keyword=orgs&appKey={key}&statusCode=200"), "total"));
        await Call(path, method: "DELETE");
        await Call(path, status: 404);
    }

    [Fact]
    public async Task PhaseFourBToolsAndForms()
    {
        await Login();
        var tables = (await Call("devtools/tables")).AsArray();
        var table = tables.Single(x => x!["tableName"]!.ToString() == "sys_user")!;
        Assert.Contains(table["columns"]!.AsArray(), c => c!["columnName"]!.ToString() == "id" && c["isPrimaryKey"]!.GetValue<bool>());
        object Config(string col, string entity = "Staff") => new { templateCategory = "CRUD", tableName = "sys_user", entityName = entity, moduleName = "office",
            columns = new[] { new { columnName = col, propertyName = "Account", controlType = "Input", queryType = "LIKE", inList = true, inForm = true } } };
        await Call("devtools/codegen/preview", Config("unknown"), 400);
        await Call("devtools/codegen/preview", Config("account", "../Staff"), 400);
        var hidden = (await Call("devtools/codegen/preview", Config("password_hash")))["files"]!.AsArray();
        Assert.Contains("JsonIgnore", hidden[0]!["content"]!.ToString());
        Assert.DoesNotContain("\"prop\":\"account\"", hidden[3]!["content"]!.ToString());
        var files = (await Call("devtools/codegen/preview", Config("account")))["files"]!.AsArray();
        AssertGeneratedPage(files, "PREVIEW");
        Assert.Equal(new[]
        {
            "server/office/Staff.cs",
            "server/office/StaffService.cs",
            "server/office/StaffController.cs",
            "web/src/modules/office/pages/StaffPage.vue"
        }, files.Select(f => f!["path"]!.GetValue<string>()));
        Assert.All(files, f => Assert.NotEmpty(f!["content"]!.ToString()));
        Assert.Contains("tenant_id", files[1]!["content"]!.ToString());
        Assert.Contains("RequirePermission", files[2]!["content"]!.ToString());
        Assert.Contains("script setup", files[3]!["content"]!.ToString());
        await Call("form-schemas", new { status = 1, code = "bad", name = "Invalid", schemaJson = "false" }, 400);
        var input = new { status = 1, code = "leave", name = "Leave", schemaJson = """{"fields":[]}""" };
        var row = await Call("form-schemas", input, 201);
        var path = "form-schemas/" + Id(row);
        await Call(path, input, method: "PUT");
        Assert.Equal(1, Number(await Call(path + "/publish", method: "POST"), "publishedVersion"));
        Assert.Equal(1, Number(await Call("form-schemas?keyword=leave"), "total"));
        Assert.Equal(input.schemaJson, (await Call(path))["schemaJson"]!.ToString());
        await Call(path, method: "DELETE");
        await Call(path, status: 404);
    }
}
