using System.Net.Http.Json;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ManagementExportsLocalizeHeadersAndTenantOptions(int kind)
    {
        await NewOwner(kind);
        await Call("users", new { account = "sheetmember", realName = "Sheet Member", status = 1, employeeStatus = "ACTIVE",
            employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition("sheetjob"), initialPassword = host.Password }, 201);
        await Call("roles", new { dataScope = 4, sortNo = 0, status = 2, code = "sheetrole", name = "Sheet Role" }, 201);

        async Task Verify(string language, string employment)
        {
            Language(language);
            var en = language == "en-US";
            var status = en ? "Enabled" : "启用";
            var employeeHeader = en ? "Employee status" : "员工状态";
            var statusHeader = en ? "Status" : "状态";
            using var csv = await api.PostAsJsonAsync("exports/users?format=csv", new { keyword = "sheetmember" });
            csv.EnsureSuccessStatusCode();
            var lines = (await csv.Content.ReadAsStringAsync()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.EndsWith($"\"{employeeHeader}\",\"{statusHeader}\"", lines[0]);
            Assert.EndsWith($"\"{employment}\",\"{status}\"", Assert.Single(lines.Skip(1)));
            Assert.DoesNotContain("ACTIVE", lines[1]);
            using var excel = await api.PostAsJsonAsync("exports/users", new { format = "xlsx", keyword = "sheetmember" });
            excel.EnsureSuccessStatusCode();
            using var stream = new MemoryStream(await excel.Content.ReadAsByteArrayAsync());
            IDictionary<string, object> row = MiniExcelV2.Importers.GetOpenXmlImporter().Query(stream, hasHeaderRow: true).Single();
            Assert.Equal("sheetmember", row[en ? "Account" : "账号"]);
            Assert.Equal(employment, row[employeeHeader]);
            Assert.Equal(status, row[statusHeader]);
        }

        await Verify("zh-CN", "在职");
        await Verify("en-US", "Active");
        var option = (await Call("dicts/all?codes=employee_status"))["employee_status"]!.AsArray()
            .Single(i => i!["value"]!.ToString() == "ACTIVE")!;
        await Call("content-translations", new { entityName = "SysDictData", entityId = Id(option), fieldName = "label",
            translations = new[] { new { langCode = "en-US", content = "=Staff" } } }, method: "PUT");
        await Verify("en-US", "'=Staff");
        using var dictionary = await api.PostAsJsonAsync("exports/dict-items", new { format = "csv", dictTypeId = option["dictTypeId"]!.ToString() });
        dictionary.EnsureSuccessStatusCode();
        var options = await dictionary.Content.ReadAsStringAsync();
        Assert.Contains("'=Staff", options);
        Assert.Contains("Enabled", options);
        Assert.Contains("Stored value", options);
        using var parameters = await api.PostAsJsonAsync("exports/parameters", new { format = "csv", keyword = "notice.content_format" });
        parameters.EnsureSuccessStatusCode();
        Assert.Contains("Rich text", await parameters.Content.ReadAsStringAsync());
        await Verify("zh-CN", "在职");
        foreach (var (resource, expected) in new[] { ("roles", "仅本人"), ("positions", "启用"), ("orgs", "启用") })
        {
            using var csv = await api.PostAsJsonAsync("exports/" + resource, new { format = "csv" });
            csv.EnsureSuccessStatusCode();
            var text = await csv.Content.ReadAsStringAsync();
            Assert.Contains(expected, text);
            Assert.Contains(resource == "roles" ? "停用" : "状态", text);
        }
    }

    [Fact]
    public async Task PlatformAdministratorCanReadOwnSessionsButCannotDisconnectSelf()
    {
        await Login();
        var current = (await Call("ops/online-users"))["items"]!.AsArray().Single(s => s!["isCurrent"]!.GetValue<bool>())!;
        var path = $"users/{current["userId"]}/sessions";
        var sid = current["sid"]!.ToString();
        var me = (await Call(path)).AsArray().Single(s => s!["isCurrent"]!.GetValue<bool>())!;
        Assert.Equal(sid, me["sid"]!.ToString());
        foreach (var url in new[] { path, path + "/" + sid })
            Assert.Equal(ErrorCodes.OpsSelfKick, (await Call(url, status: 409, method: "DELETE"))["code"]!.ToString());
        await OverridePolicy("auth.session_admin", "SELF");
        Assert.Contains((await Call(path)).AsArray(), s => s!["sid"]!.ToString() == sid);
        await Call(path + "/" + sid, status: 403, method: "DELETE");
        await Call("auth/me");
    }

    [Fact]
    public void AuditTenantNamesUseOneLookupPerNonEmptyPage()
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var platform = db.Main.Get<Tenant>(Store.Platform);
        scope.ServiceProvider.GetRequiredService<Access>().Load(db.Main.Get<User>(platform.AdminUserId), platform);
        var trace = Guid.NewGuid().ToString("N");
        var rows = Enumerable.Range(0, 12).Select(i => new AuditLog
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = platform.Id, TraceId = trace,
            Action = "REVIEW", StatusCode = 200, CreatedAt = DateTime.UtcNow.AddSeconds(-i)
        }).ToList();
        db.Main.Db.Insertable(rows).ExecuteCommand();
        var audits = scope.ServiceProvider.GetRequiredService<Audits>();
        var lookups = 0;
        db.Main.Db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("sys_tenant", StringComparison.OrdinalIgnoreCase)) lookups++;
        };
        var query = new AuditQuery { TraceId = trace };
        query.ConfigureSize(rows.Count, rows.Count);
        var page = audits.Logs(query);
        Assert.Equal(rows.Count, page.Items.Count);
        Assert.All(page.Items, log => Assert.Equal(platform.Name, log.TenantName));
        Assert.Equal(1, lookups);
        query.Page = 2;
        Assert.Empty(audits.Logs(query).Items);
        Assert.Equal(1, lookups);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AuditTenantNamesFollowTheOwningWorkspaceAcrossQueriesAndExports(int kind)
    {
        if (kind == 0) await Login();
        var tenantId = kind == 0 ? Store.Platform : long.Parse(Id(await NewOwner(kind)));
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenant = db.Main.Get<Tenant>(tenantId);
        var store = db.For(tenant);
        var trace = Guid.NewGuid().ToString("N");
        var row = new AuditLog
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), TenantId = tenant.Id, TargetTenantId = Store.Platform,
            LogType = "RUNTIME", TraceId = trace, Action = "REVIEW", StatusCode = 500, CreatedAt = DateTime.UtcNow
        };
        store.Db.Insertable(row).ExecuteCommand();

        foreach (var path in new[] { "audit/logs", "audit/runtime-logs" })
        {
            var log = Assert.Single((await Call($"{path}?traceId={trace}"))["items"]!.AsArray())!;
            Assert.Equal(tenant.Name, log["tenantName"]?.ToString());
            Assert.Equal(tenantId.ToString(), log["tenantId"]!.ToString());
        }
        Assert.Equal(tenant.Name, (await Call($"audit/logs/{row.Id}"))["tenantName"]?.ToString());
        var trail = await Call($"audit/correlations/{trace}");
        Assert.Equal(tenant.Name, Assert.Single(trail["logs"]!.AsArray())!["tenantName"]?.ToString());
        Assert.Equal(tenant.Name, Assert.Single(trail["groups"]!["RUNTIME"]!.AsArray())!["tenantName"]?.ToString());

        using var export = await api.PostAsJsonAsync("audit/logs/export", new { format = "xlsx", traceId = trace });
        export.EnsureSuccessStatusCode();
        using var stream = new MemoryStream(await export.Content.ReadAsByteArrayAsync());
        IDictionary<string, object> cells = MiniExcelV2.Importers.GetOpenXmlImporter().Query(stream, hasHeaderRow: true).Single();
        Assert.Equal(tenant.Name, cells["租户"]);
        if (kind == 0) Assert.Equal(tenant.Name, cells["目标租户"]);
        else
        {
            Assert.DoesNotContain(db.Main.Get<Tenant>(Store.Platform).Name, cells.Values);
            await NewOwner(1);
            await Call($"audit/logs/{row.Id}", status: 404);
            Assert.Empty((await Call($"audit/correlations/{trace}"))["logs"]!.AsArray());
        }
    }

    [Fact]
    public async Task AuditExportsLocalizeCategoryActionAndSourceButKeepHttpStatus()
    {
        await Login();
        var platformName = (await Call("auth/me"))["tenant"]!["name"]!.ToString();
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            Language(language);
            var en = language == "en-US";
            using var csv = await api.PostAsJsonAsync("exports/audit-logs", new { format = "csv", logType = "LOGIN" });
            csv.EnsureSuccessStatusCode();
            var text = await csv.Content.ReadAsStringAsync();
            Assert.Contains(en ? "\"Tenant\"" : "\"租户\"", text);
            Assert.Contains(platformName, text);
            Assert.Contains(en ? "Log category" : "日志类别", text);
            Assert.Contains(en ? "Sign-in logs" : "登录日志", text);
            Assert.Contains(en ? "Sign in" : "登录", text);
            Assert.Contains(en ? "Online logs" : "在线日志", text);
            Assert.Contains("200", text);
            Assert.DoesNotContain("\"LOGIN\"", text);
        }
    }
}
