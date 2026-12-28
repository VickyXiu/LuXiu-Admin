using LuXiu.Core;
using LuXiu.Application;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private async Task ArchiveWorkbenchHistory()
    {
        const string path = "audit/archive-settings";
        var current = await Call(path);
        await Call(path, new
        {
            autoArchiveEnabled = false, auditEnabled = true, runtimeEnabled = true, taskEnabled = true,
            openApiEnabled = true, openApiRetentionDays = 90, taskRetentionDays = 1, runAt = "00:00",
            auditRetentionDays = 1, runtimeRetentionDays = 30, version = Number(current, "version")
        }, method: "PUT");
        await Call(path + "/run", method: "POST");
    }

    [Fact]
    public async Task WorkbenchContractKeepsExistingFieldsAndDeclaresNullableCards()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var schemas = document["components"]!["schemas"]!;
        var summary = schemas["WorkSummary"]!;
        var fields = summary["properties"]!.AsObject();
        foreach (var key in new[] { "identity", "shortcuts", "todos", "tenantExpiry", "alerts", "recentNotices", "unread", "statistics" })
            Assert.True(fields.ContainsKey(key));
        foreach (var key in new[] { "activityTrend", "taskHealth", "tenantPackage", "quickReports" })
        {
            Assert.True(fields[key]!["nullable"]!.GetValue<bool>());
            Assert.DoesNotContain(summary["required"]!.AsArray(), item => item!.ToString() == key);
        }
        var online = schemas["WorkStatistics"]!["properties"]!["onlineSessions"]!;
        Assert.True(online["nullable"]!.GetValue<bool>());
        Assert.Equal("integer", online["type"]!.ToString());
        Assert.Equal("date", schemas["WorkActivityDay"]!["properties"]!["date"]!["format"]!.ToString());
        Assert.True(schemas["WorkTaskHealth"]!["properties"]!["successRate"]!["nullable"]!.GetValue<bool>());
        Assert.Equal("string", schemas["QuickReport"]!["properties"]!["id"]!["type"]!.ToString());
    }

    [Fact]
    public async Task WorkbenchMetricsUseTenantSessionsAndSevenShanghaiDates()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        using var client = probe.api;
        await probe.Login();
        var platform = client.DefaultRequestHeaders.Authorization;
        var sharedId = Id(await probe.CreateTenant(1, isolated.Password));
        var dedicatedId = Id(await probe.CreateTenant(2, isolated.Password));
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var shared = db.For(db.Main.Get<Tenant>(long.Parse(sharedId)));
        var dedicated = db.For(db.Main.Get<Tenant>(long.Parse(dedicatedId)));
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date;
        var start = new DateTimeOffset(today.AddDays(-6), TimeSpan.FromHours(8)).UtcDateTime;

        static void Audit(Store store, string type, DateTime instant) =>
            store.Db.Insertable(new AuditLog
            {
                Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = store.Owner,
                LogType = type, CreatedAt = instant, StatusCode = type == "RUNTIME" ? 500 : 200
            }).ExecuteCommand();
        static void Execution(Store store, string status, DateTime instant) =>
            store.Db.Insertable(new ScheduledTaskLog
            {
                Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = store.Owner,
                TaskId = store.Rows<ScheduledTask>().First().Id, Status = status,
                StartedAt = instant, FinishedAt = instant
            }).ExecuteCommand();

        Audit(db.Main, "OPERATION", start);
        Audit(shared, "LOGIN", start.AddSeconds(-1));
        Audit(shared, "LOGIN", start);
        Audit(shared, "OPERATION", start.AddDays(1).AddSeconds(-1));
        Audit(shared, "OPERATION", start.AddDays(1));
        Audit(shared, "OPERATION", start.AddDays(1).AddHours(10));
        Audit(shared, "RUNTIME", start.AddDays(2));
        Audit(shared, "LOGIN", start.AddDays(7));
        Audit(dedicated, "LOGIN", start.AddDays(2));
        Execution(db.Main, "FAILED", start);
        Execution(shared, "FAILED", start.AddSeconds(-1));
        Execution(shared, "SUCCESS", start);
        Execution(shared, "SUCCESS", start.AddDays(2));
        Execution(shared, "FAILED", start.AddDays(3));
        Execution(shared, "SKIPPED_LOCKED", start.AddDays(4));
        Execution(shared, "FAILED", start.AddDays(7));

        async Task SignIn(string tenantId) =>
            probe.Token(await probe.Call("auth/login", new { tenantId, account = "owner", password = isolated.Password }));
        async Task<JsonArray> Metrics(int sessions, int succeeded, int failed, decimal? rate)
        {
            var summary = await probe.Call("workbench/summary");
            Assert.Null(summary["tenantPackage"]);
            Assert.Empty(summary["quickReports"]!.AsArray());
            Assert.Equal(sessions, Number(summary["statistics"]!, "onlineSessions"));
            Assert.Equal(sessions, Number(await probe.Call("ops/online-users"), "total"));
            var health = summary["taskHealth"]!;
            Assert.Equal(succeeded + failed, Number(health, "total"));
            Assert.Equal(succeeded, Number(health, "succeeded"));
            Assert.Equal(failed, Number(health, "failed"));
            Assert.True(health.AsObject().ContainsKey("successRate"));
            Assert.Equal(rate, health["successRate"]?.GetValue<decimal>());
            var days = summary["activityTrend"]!.AsArray();
            Assert.Equal(Enumerable.Range(-6, 7).Select(d => today.AddDays(d).ToString("yyyy-MM-dd")),
                days.Select(day => day!["date"]!.ToString()));
            return days;
        }

        await SignIn(sharedId);
        var first = client.DefaultRequestHeaders.Authorization;
        await SignIn(sharedId);
        var days = await Metrics(2, 2, 1, 66.67m);
        Assert.Equal([1, 0, 0, 0, 0, 0, 2], days.Select(day => Number(day!, "logins")));
        Assert.Equal([1, 2, 0, 0, 0, 0, 0], days.Select(day => Number(day!, "operations")));
        await probe.Call("auth/logout", method: "POST");
        client.DefaultRequestHeaders.Authorization = first;
        // 即使保留期短于七天，也应按原始执行/审计时间统计，不能把归档时间当作发生时间。
        await probe.ArchiveWorkbenchHistory();
        Assert.True(shared.Rows<LogArchive>().Any(x => x.LogType == "TASK"));
        Assert.True(shared.Rows<LogArchive>().Any(x => x.LogType == "LOGIN"));
        // 手动执行归档本身也产生一条成功的任务历史。
        Assert.True(shared.Rows<ScheduledTaskLog>().Any(x => x.TaskCode == ScheduledTaskSeed.Archive && x.Status == "SUCCESS"));
        var afterArchive = await Metrics(1, 3, 1, 75m);
        Assert.Equal(1, Number(afterArchive[0]!, "logins"));
        Assert.Equal(2, Number(afterArchive[1]!, "operations"));
        await SignIn(dedicatedId);
        var independent = await Metrics(1, 0, 0, null);
        Assert.Equal(1, Number(independent[2]!, "logins"));
        Assert.Equal(0, Number(independent[0]!, "logins"));
        client.DefaultRequestHeaders.Authorization = platform;
        var own = await Metrics(1, 0, 1, 0m);
        Assert.Equal(1, Number(own[0]!, "operations"));
        Assert.Equal(0, Number(own[0]!, "logins"));
    }

    [Fact]
    public async Task WorkbenchSignedTenantOverviewDoesNotGrantInternalMetrics()
    {
        await Login();
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        const string code = "platform.tenant.overview";
        var policy = main.Rows<EndpointPolicy>().Single(p => p.Code == code);
        try
        {
            main.Db.Updateable<EndpointPolicy>().SetColumns(p => p.Enabled == true).Where(p => p.Code == code).ExecuteCommand();
            var app = await Call("open-api/apps", new
            {
                name = "Tenant overview", allowedScopes = new[] { code }, status = 1, rateLimitPerMin = 100
            }, 201);
            var result = await InvokeOpen(app, code);
            Assert.True(result.Status == 200, result.Code);
            var summary = result.Data!;
            Assert.NotNull(summary["tenantExpiry"]);
            Assert.Null(summary["statistics"]!["onlineSessions"]);
            Assert.Null(summary["activityTrend"]);
            Assert.Null(summary["taskHealth"]);
            Assert.Null(summary["tenantPackage"]);
            Assert.Null(summary["quickReports"]);
        }
        finally { main.Db.Updateable(policy).ExecuteCommand(); }
    }

    [Fact]
    public async Task WorkbenchMetricsRespectIndividualPermissionsAndOrganizationScope()
    {
        var tenantId = Id(await NewOwner());
        var owner = api.DefaultRequestHeaders.Authorization;
        var posId = await CreatePosition();
        async Task Check(string account, string? permission, int scope, bool sessions, bool audits, bool tasks)
        {
            api.DefaultRequestHeaders.Authorization = owner;
            string[] roles = permission == null ? [] : [Id(await Call("roles", new
            {
                sortNo = 0, status = 1, code = account, name = account, dataScope = scope, permissionCodes = new[] { permission }
            }, 201))];
            await Call("users", new
            {
                status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId,
                account, realName = account, initialPassword = host.Password, roleIds = roles
            }, 201);
            Token(await Call("auth/login", new { tenantId, account, password = host.Password }));
            var summary = await Call("workbench/summary");
            Assert.NotNull(summary["unread"]);
            Assert.NotNull(summary["todos"]);
            Assert.Null(summary["quickReports"]);
            Assert.True(summary["statistics"]!.AsObject().ContainsKey("onlineSessions"));
            Assert.True(summary.AsObject().ContainsKey("activityTrend"));
            Assert.True(summary.AsObject().ContainsKey("taskHealth"));
            Assert.Equal(sessions, summary["statistics"]!["onlineSessions"] != null);
            Assert.Equal(audits, summary["activityTrend"] != null);
            Assert.Equal(tasks, summary["taskHealth"] != null);
        }

        await Check("member", null, 4, false, false, false);
        await Check("limited", "user.view", 4, false, false, false);
        await Check("directory", "user.view", 1, true, false, false);
        await Check("sessions", "user.sessions", 1, true, false, false);
        await Check("auditor", "audit.view", 1, false, true, false);
        await Check("operator", "ops.view", 1, true, false, true);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WorkbenchPackageUsesCurrentTenantAndUnrestrictedCounts(int kind)
    {
        await Login();
        var code = "plan" + Guid.NewGuid().ToString("N")[..10];
        var menuIds = Flatten(await Call("tenant-packages/grantable-menus")).Select(Id).ToArray();
        var packageId = Id(await Call("tenant-packages", new { status = 1, code, name = code, menuIds }, 201));
        var expiry = new DateTimeOffset(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date.AddDays(10),
            TimeSpan.FromHours(8));
        var tenant = await Call("tenants", new
        {
            code, name = code, tenantType = kind, configId = code, packageId, status = 1, adminRealName = "Owner",
            adminAccount = "owner", adminPassword = host.Password, dbType = host.UseMySql ? 0 : 2,
            connection = kind == 2 && host.UseMySql ? host.NewDatabase() : null,
            expireTime = kind == 1 ? expiry : (DateTimeOffset?)null
        }, 201);
        var tenantId = Id(tenant);
        Assert.Null((await Call("workbench/summary"))["tenantPackage"]);
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        var position = await CreatePosition();
        foreach (var (account, status) in new[] { ("ordinary", 1), ("inactive", 2) })
            await Call("users", new
            {
                status, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = position,
                account, realName = account, initialPassword = host.Password
            }, 201);
        var summary = await Call("workbench/summary");
        var plan = summary["tenantPackage"]!;
        Assert.Equal(code, plan["packageName"]!.ToString());
        Assert.Equal(3, Number(plan, "totalUsers"));
        Assert.Equal(2, Number(plan, "enabledUsers"));
        Assert.Equal(Number(summary["statistics"]!, "users"), Number(plan, "totalUsers"));
        Assert.Equal(kind == 1 ? expiry : (DateTimeOffset?)null, plan["expiresAt"]?.GetValue<DateTimeOffset>());
        Assert.Equal(kind == 1 ? 10 : (int?)null, plan["daysRemaining"]?.GetValue<int>());
        Token(await Call("auth/login", new { tenantId, account = "ordinary", password = host.Password }));
        Assert.Null((await Call("workbench/summary"))["tenantPackage"]);
    }

    [Fact]
    public async Task WorkbenchQuickReportsRankVisibleEnabledReportsAndRespectRevocation()
    {
        var tenantId = Id(await NewOwner());
        var owner = api.DefaultRequestHeaders.Authorization;
        var datasets = (await Call("reports/options"))["datasets"]!.AsArray();
        var staff = datasets.Single(d => d!["code"]!.ToString() == ReportDatasetSeed.Staff)!;
        var files = datasets.Single(d => d!["code"]!.ToString() == "files")!;

        async Task<string> Create(string code, JsonNode dataset, int status) => Id(await Call("reports", new
        {
            status, code, name = "Report " + code, datasetId = Id(dataset), configJson = "{}"
        }, 201));
        async Task<JsonArray> Cards() => (await Call("workbench/summary"))["quickReports"]!.AsArray();
        var popular = await Create("staff0", staff, 1);
        for (var i = 1; i <= 6; i++) await Create("staff" + i, staff, 1);
        var disabled = await Create("disabled", staff, 2);
        var other = await Create("storage", files, 1);
        await Call($"reports/{popular}/query", new { pageSize = 1 });
        var cards = await Cards();
        Assert.Equal(6, cards.Count);
        var top = cards[0]!;
        Assert.Equal(popular, Id(top));
        Assert.Equal("staff0", top["code"]!.ToString());
        Assert.Equal("Report staff0", top["name"]!.ToString());
        Assert.Equal(staff["description"]!.ToString(), top["description"]!.ToString());
        Assert.DoesNotContain(cards, r => Id(r!) == disabled);
        Assert.Contains(cards, r => Id(r!) == other);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(tenantId)));
        var path = $"/api/v1/reports/{popular}/query";
        var time = DateTime.UtcNow.AddDays(-2);
        Assert.Equal(1, store.Db.Updateable<AuditLog>().SetColumns(x => x.CreatedAt == time)
            .Where(x => x.TenantId == store.Owner && x.RequestPath == path).ExecuteCommand());
        await ArchiveWorkbenchHistory();
        Assert.False(store.Rows<AuditLog>().Any(x => x.RequestPath == path));
        Assert.Equal(popular, Id((await Cards())[0]!));

        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "analyst", name = "Analyst",
            dataScope = 4, permissionCodes = new[] { "report.view", "user.view" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0,
            posId = await CreatePosition(), account = "analyst", realName = "Analyst", initialPassword = host.Password,
            roleIds = new[] { role } }, 201);
        Token(await Call("auth/login", new { tenantId, account = "analyst", password = host.Password }));
        var analyst = api.DefaultRequestHeaders.Authorization;
        var mine = await Cards();
        Assert.Equal(6, mine.Count);
        Assert.DoesNotContain(mine, r => Id(r!) == other || Id(r!) == popular);
        api.DefaultRequestHeaders.Authorization = owner;
        await Call($"report-datasets/{Id(staff)}/grants", new { tenantIds = Array.Empty<string>() }, method: "PUT");
        Assert.Equal(other, Id(Assert.Single(await Cards())!));
        api.DefaultRequestHeaders.Authorization = analyst;
        Assert.Empty(await Cards());
        await NewOwner(2);
        Assert.Empty(await Cards());
    }
}
