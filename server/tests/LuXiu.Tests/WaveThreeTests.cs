using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using StackExchange.Redis;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletedTenantsCannotKeepPackagesInUse(bool orphanedGrant)
    {
        await Login();
        var code = "pkg" + Guid.NewGuid().ToString("N")[..10];
        var menus = Flatten(await Call("tenant-packages/grantable-menus"));
        var menu = Id(menus.First(m => m["permissionCode"]?.ToString() == "user.view"));
        var packageId = Id(await Call("tenant-packages", new { code, name = code, status = 1, menuIds = new[] { menu } }, 201));
        var path = "tenant-packages/" + packageId;
        async Task<long> CreateMember(string suffix) => long.Parse(Id(await Call("tenants", new
        {
            code = code + suffix, name = code + suffix, packageId, tenantType = 1, status = 1,
            adminRealName = "Owner", adminAccount = "owner"
        }, 201)));
        var first = await CreateMember("a");
        var second = await CreateMember("b");
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        if (orphanedGrant)
        {
            // 模拟租户已被软删，但授权快照仍在。
            main.Remove(main.Get<Tenant>(first));
            Assert.True(main.Rows<TenantFeatureGrant>().Any(g => g.TenantId == first));
        }
        else
        {
            await Call($"tenants/{first}", method: "DELETE");
            Assert.False(main.Rows<TenantFeatureGrant>().Any(g => g.TenantId == first));
        }
        Assert.True(main.Rows<TenantFeatureGrantHistory>().Any(h => h.TenantId == first));
        Assert.True(main.Rows<TenantFeatureGrant>().Any(g => g.TenantId == second));
        // 尚未删除的企业，即使已停用也仍持有套餐。
        await Call($"tenants/{second}/status", new { status = 2, version = 0 }, method: "PUT");
        var conflict = await Call(path, status: 409, method: "DELETE");
        Assert.Equal(ErrorCodes.PackageInUse, conflict["code"]!.ToString());
        await Call($"tenants/{second}", method: "DELETE");
        await Call(path, method: "DELETE");
        Assert.False(main.Rows<TenantFeatureGrant>().Any(g => g.TenantId == second));
        Assert.True(main.Rows<TenantFeatureGrantHistory>().Any(h => h.TenantId == second));
        await Call(path, status: 404);
    }

    [Fact]
    public async Task WaveThreeFeaturePackagesAndImmediateFiltering()
    {
        await Login();
        var tenant = Id(await CreateTenant(2, host.Password));
        var system = api.DefaultRequestHeaders.Authorization;
        var grants = $"tenants/{tenant}/feature-grants";
        var tree = Flatten(await Call("tenant-packages/grantable-menus")).ToList();
        Assert.DoesNotContain(tree, m => m["superAdminOnly"]!.GetValue<bool>());
        var menu = Id(tree.First(m => m["permissionCode"]?.ToString() == "user.view"));
        var package = await Call("tenant-packages", new { status = 1, code = "staff", name = "Staff", menuIds = new[] { menu } }, 201);
        var preview = await Call(grants + "/preview", new { packageId = Id(package) });
        await Call(grants, new { packageId = Id(package), version = 1 }, 409, "PUT");
        var request = new { packageId = Id(package), version = 1, reason = "approved", confirmedRemovedMenuIds = preview["removedMenuIds"] };
        var granted = await Call(grants, request, method: "PUT");
        Assert.Equal(2, Number(granted, "version"));
        Assert.Contains(granted["grantedMenuIds"]!.AsArray(), i => i!.GetValue<string>() == menu);
        await Call(grants, request, 409, "PUT");
        await Call("tenant-packages/" + Id(package), status: 409, method: "DELETE");
        Assert.Equal(2, Number(await Call(grants + "/history"), "total"));
        Token(await Call("auth/login", new { tenantId = tenant, account = "owner", password = host.Password }));
        var owner = api.DefaultRequestHeaders.Authorization;
        await Call("tenant-packages", status: 403);
        await Call("users");
        await Call("roles", status: 403);
        api.DefaultRequestHeaders.Authorization = system;
        await Call(grants, new { grantedMenuIds = Array.Empty<string>(), version = 2,
            confirmedRemovedMenuIds = granted["grantedMenuIds"] }, method: "PUT");
        await Call("tenant-packages/" + Id(package), method: "DELETE");
        api.DefaultRequestHeaders.Authorization = owner;
        await Call("users", status: 403);
        await Call("account/profile");
    }

    [Fact]
    public async Task WaveThreeLoginPolicyAndReverseMembership()
    {
        await Login();
        var tenantId = Id(await CreateTenant(1, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        var id = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "worker", realName = "Worker", initialPassword = host.Password }, 201));
        var role = Id(await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, name = "Staff", code = "team", permissionCodes = new[] { "user.view" } }, 201));
        string path = $"roles/{role}/";
        var member = new { userIds = new[] { id } };
        Assert.Equal(id, Id((await Call(path + "candidate-users?keyword=wor"))["items"]![0]!));
        await Call(path + "users", new { userIds = new[] { id, (await Call("auth/me"))["userId"]!.ToString() } }, 403);
        Assert.Equal(0, Number(await Call(path + "users"), "total"));
        Assert.Equal(1, Number(await Call(path + "users", member), "updatedCount"));
        Assert.Equal(0, Number(await Call(path + "users", member), "updatedCount"));
        Assert.Equal(1, Number(await Call(path + "users"), "total"));
        Assert.Equal(0, Number(await Call(path + "candidate-users"), "total"));
        Assert.Equal(1, Number(await Call(path + "users", member, method: "DELETE"), "updatedCount"));

        var invalid = new { tenantId, account = "worker", password = "invalid" };
        for (int i = 4; i > 0; i--)
            Assert.Equal(i, Number((await Call("auth/login", invalid, 401))["details"]!, "remainingAttempts"));
        var locked = await Call("auth/login", invalid, 423);
        Assert.Equal("ACCOUNT_LOCKED", locked["code"]!.ToString());
        Assert.InRange(Number(locked["details"]!, "retryAfter"), 1, 900);
        var valid = new { tenantId, account = "worker", password = host.Password };
        await Call("auth/login", valid, 423);
        var alert = Assert.Single((await Call("notifications?businessType=SYSTEM_ALERT"))["items"]!.AsArray());
        Assert.Equal("SYSTEM_ALERT", alert!["businessType"]!.ToString());
        Assert.Equal(Id(alert), Id(Assert.Single((await Call("notifications?category=SECURITY"))["items"]!.AsArray())!));
        await Call("notifications?businessType=ACCOUNT_LOCKED", status: 400);
        Assert.Equal("/users?detail=" + id, alert!["targetPath"]!.ToString());
        Assert.Equal(1, Number(await Call("users/lock-history?locked=true&userId=" + id), "total"));
        await Call("users/" + id + "/unlock", method: "POST");
        Assert.Equal(1, Number(await Call("users/lock-history?locked=false&userId=" + id), "total"));
        Assert.Null((await Call("users/" + id))["lockedUntil"]);
        await Call("auth/login", valid);
    }

    [Fact]
    public async Task WaveThreeProfileAvatarAndTenantStorage()
    {
        await Login();
        var first = Id(await CreateTenant(2, host.Password));
        var second = Id(await CreateTenant(1, host.Password));
        async Task Owner(string tenantId) =>
            Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        await Owner(first);
        const string storage = "storage-configs";
        var local = await Call(storage, new { isDefault = false, status = 1, pathStyle = true, code = "internal", name = "Internal", provider = "LOCAL", basePath = "internal" }, 201);
        var path = storage + "/" + Id(local);
        Assert.True((await Call(path + "/test", method: "POST"))["reachable"]!.GetValue<bool>());
        await Call(path + "/default", method: "PUT");
        var secret = Guid.NewGuid().ToString("N");
        object Remote(string value) => new { isDefault = false, status = 1, pathStyle = true, code = "remote", name = "Remote", provider = "S3", bucket = "files",
            endpoint = "https://storage.example.org", accessKey = value, secretKey = value };
        var remote = await Call(storage, Remote(secret), 201);
        var changed = await Call(storage + "/" + Id(remote), Remote(""), method: "PUT");
        Assert.True(changed["hasCredentials"]!.GetValue<bool>());
        Assert.DoesNotContain(secret, changed.ToString());

        const string phone = "13800001123";
        const string profile = "account/profile";
        var saved = await Call(profile, new { realName = "Owner", nickName = "Op", phone, email = "owner@example.org" }, method: "PUT");
        Assert.Equal(phone, saved["phone"]!.ToString());
        Assert.Equal(phone, (await Call(profile))["phone"]!.ToString());
        Assert.Contains("*", (await Call("auth/me"))["phone"]!.ToString());
        Assert.Contains("*", (await Call("users"))["items"]![0]!["phone"]!.ToString());
        await Call(profile, new { realName = "Owner", phone = "138****1123" }, 400, "PUT");
        async Task<JsonNode> Avatar(byte[] image, int status, string mime = "image/png")
        {
            using var form = new MultipartFormDataContent();
            using var content = new ByteArrayContent(image);
            content.Headers.ContentType = new(mime);
            form.Add(content, "file", "profile.png");
            using var response = await api.PostAsync("account/avatar", form);
            var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
            Assert.True((int)response.StatusCode == status, json.ToString());
            return json;
        }
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        await Avatar(png, 400, "image/gif");
        await Avatar(png, 400, "image/jpeg");
        await Avatar(png[..40], 400); // 文件头和尺寸有效，像素内容截断。
        await Avatar(new byte[40], 400);
        await Avatar([.. png, .. new byte[2097152]], 400);
        var result = (await Avatar(png, 200))["data"]!;
        var url = result["avatarUrl"]!.ToString();
        Assert.Equal("/api/v1/account/avatar/" + result["fileId"], url);
        Assert.Equal(url, (await Call(profile))["avatar"]!.ToString());
        Assert.Equal(png, await api.GetByteArrayAsync(url));
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(first)));
        var file = store.Get<FileObject>(long.Parse(result["fileId"]!.ToString()));
        Assert.Equal(Id(local), file.StorageConfigId.ToString());
        await Owner(second);
        await Call(url, status: 404);
        await Call(path, status: 404);
        Assert.Equal("local-default", Assert.Single((await Call(storage))["items"]!.AsArray())!["code"]!.ToString());
    }

    [Fact]
    public async Task WaveThreeNoticeFilesRequireAudienceOrManagement()
    {
        await Login();
        var tenantId = Id(await CreateTenant(2, host.Password));
        await Switch(tenantId);
        var publisher = api.DefaultRequestHeaders.Authorization;
        var employee = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "reader", realName = "Reader", initialPassword = host.Password }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "other", realName = "Other", initialPassword = host.Password }, 201);
        var data = Encoding.UTF8.GetBytes("Agenda");
        var attachment = Id(await UploadForm("files/upload", data, "agenda.txt", "bizType", "meeting", 201));
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Meeting", content = "Agenda", audienceType = "USER",
            audienceIds = new[] { employee }, attachmentFileIds = new[] { attachment } }, 201);
        var path = "notices/" + Id(draft);
        var download = path + "/attachments/" + attachment + "/download";
        Assert.Equal(attachment, Id((await Call(path))["attachments"]![0]!));
        await Call("files/" + attachment, status: 409, method: "DELETE");
        async Task Use(string account) => Token(await Call("auth/login", new { account, password = host.Password, tenantId }));
        await Use("reader");
        await Call(download, status: 404);
        api.DefaultRequestHeaders.Authorization = publisher;
        var published = await Call(path + "/publish", Revision(draft));
        await Use("other");
        await Call(download, status: 404);
        await Use("reader");
        await Call("files", status: 403);
        Assert.Equal(data, await api.GetByteArrayAsync(download));
        api.DefaultRequestHeaders.Authorization = publisher;
        await Call(path + "/withdraw", Revision(published));
        await Use("reader");
        await Call(download, status: 404);
    }

    [Fact]
    public async Task WaveThreeSpreadsheetRoundTripAndFilteredExports()
    {
        await Login();
        async Task<byte[]> Sheet(string path, object query)
        {
            using var result = await api.PostAsJsonAsync(path, query);
            Assert.True(result.IsSuccessStatusCode, path + " " + result.StatusCode);
            Assert.Equal(Workbooks.Excel, result.Content.Headers.ContentType!.MediaType);
            return await result.Content.ReadAsByteArrayAsync();
        }
        foreach (var path in new[] { "exports/tenants", "exports/audit-logs", "audit/logs/export" })
            Assert.NotEmpty(MiniExcelV2.Importers.GetOpenXmlImporter().Query(new MemoryStream(await Sheet(path, new { }))));
        var tenantId = Id(await CreateTenant(1, host.Password));
        Token(await Call("auth/login", new { tenantId, account = "owner", password = host.Password }));
        await Call("exports/tenants", new { }, 403);
        await Call("exports/unknown", new { }, 404);
        await CreatePosition("ENG");
        foreach (var kind in new[] { "orgs", "users" })
        {
            var template = await api.GetByteArrayAsync($"org-imports/template?kind={kind}&format=xlsx");
            using var stream = new MemoryStream(template);
            IDictionary<string, object> headers = MiniExcelV2.Importers.GetOpenXmlImporter().Query(stream).Single();
            Assert.Equal(kind == "orgs" ? "code" : "account", headers["A"]);
            if (kind == "users")
            {
                Assert.Contains(headers["J"].ToString(), new[] { "sortNo（必填）", "sortNo (required)" });
                Assert.Contains(headers["D"].ToString(), new[] { "posCode（必填）", "posCode (required)" });
                using var invalid = new MemoryStream();
                MiniExcelV2.Exporters.GetOpenXmlExporter().Export(invalid, new[] { new { account = "missing", realName = "Missing", orgCode = "HQ",
                    posCode = "", phone = "", email = "", employeeStatus = "ACTIVE", employmentType = "FULL_TIME", status = 1, sortNo = 0 } });
                var rejected = await UploadForm("org-imports/preview", invalid.ToArray(), "missing.xlsx", "kind", kind, 200);
                Assert.Equal(1, Number(rejected["summary"]!, "errorCount"));
                Assert.Contains("posCode", rejected["rows"]![0]!["reason"]!.ToString());
            }
            using var sheet = new MemoryStream();
            object rows = kind == "orgs"
                ? new[] { new { code = "HQ", name = "Head", parentCode = "", orgType = "301", sortNo = 1, remark = "", status = 1 } }
                : new[] { new { account = "acme", realName = "Acme", orgCode = "HQ", posCode = "ENG", phone = "13912345678", email = "", employeeStatus = "ACTIVE", employmentType = "FULL_TIME", status = 1, sortNo = 0 } };
            MiniExcelV2.Exporters.GetOpenXmlExporter().Export(sheet, rows);
            var preview = await UploadForm("org-imports/preview", sheet.ToArray(), "org.xlsx", "kind", kind, 200);
            Assert.Equal(1, Number(preview["summary"]!, "createCount"));
            var commit = new { mode = "UPSERT", skipErrors = false, importToken = preview["importToken"]!.ToString() };
            Assert.Equal(1, Number(await Call("org-imports/commit", commit), "createdCount"));
            await Call("org-imports/commit", commit, 409);
        }
        await Call("positions", new { sortNo = 0, status = 1, code = "director", name = "=Director" }, 201);
        await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "dept", name = "Team" }, 201);
        foreach (var resource in new[] { "users", "roles", "orgs", "positions" })
        {
            using var output = new MemoryStream(await Sheet("exports/" + resource, new { format = "xlsx" }));
            Assert.NotEmpty(MiniExcelV2.Importers.GetOpenXmlImporter().Query(output, hasHeaderRow: true));
        }
        var csv = await api.PostAsJsonAsync("exports/users?format=csv", new { keyword = "acme" });
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("acme", text);
        Assert.DoesNotContain("owner", text);
        Assert.DoesNotContain("13912345678", text);
        Assert.Contains("'=Director", await (await api.PostAsJsonAsync("exports/positions", new { format = "csv" })).Content.ReadAsStringAsync());
        await Call("exports/users", new { format = "exe" }, 400);
    }

    [Fact]
    public async Task WaveThreeOperationsHealthDocsAndCacheIsolation()
    {
        var health = JsonNode.Parse(await api.GetStringAsync("/health"))!;
        Assert.Equal("Healthy", health["status"]!.ToString());
        await Call("ops/interface-docs", status: 401);
        await Login();
        var docs = (await Call("ops/interface-docs")).AsArray().SelectMany(g => g!["items"]!.AsArray()).ToList();
        Assert.Contains(docs, d => d!["path"]!.ToString() == "/api/v1/ops/cache/clear" &&
            d["permissions"]![0]!.ToString() == "ops.manage" && d["summary"]!.ToString().Contains("清除"));
        var db = host.Services.GetService<IConnectionMultiplexer>()?.GetDatabase();
        var key = host.RedisNamespace + ":" + Store.System + ":permission:probe";
        var outside = host.RedisNamespace + ":permissions:probe";
        db?.StringSet(key, "entry", TimeSpan.FromMinutes(1));
        db?.StringSet(outside, "entry", TimeSpan.FromMinutes(1));
        var groups = await Call("ops/cache/groups");
        Assert.DoesNotContain("entry", groups.ToString());
        Assert.False(groups.AsArray().Single(x => x!["groupCode"]!.ToString() == "session")!["clearable"]!.GetValue<bool>());
        await Call("ops/cache/clear", new { groupCode = "session" }, 400);
        await Call("ops/cache/clear", new { groupCode = "*" }, 400);
        var result = await Call("ops/cache/clear", new { groupCode = "permission" });
        if (db != null)
        {
            Assert.Equal(1, Number(result, "deletedCount"));
            Assert.False(db.KeyExists(key));
            Assert.True(db.KeyDelete(outside));
        }
        await Call("dicts/all");
        Assert.True(Number(await Call("ops/cache/clear", new { groupCode = "dictionary" }), "deletedCount") >= 1);
        await Call("auth/me");
    }

    [Fact]
    public async Task WaveThreeArchiveRetentionAndRuntimeFilters()
    {
        await Login();
        const string path = "audit/archive-settings";
        var current = await Call(path);
        await Call(path, new { autoArchiveEnabled = true, auditEnabled = true, runtimeEnabled = true, taskEnabled = true, openApiEnabled = true, openApiRetentionDays = 90, taskRetentionDays = 30, runAt = "00:00", auditRetentionDays = 0, runtimeRetentionDays = 30 }, 400, "PUT");
        await Call(path, new { auditEnabled = true, runtimeEnabled = true, taskEnabled = true, openApiEnabled = true, openApiRetentionDays = 90, taskRetentionDays = 30, runAt = "00:00", auditRetentionDays = 90, runtimeRetentionDays = 30,
            autoArchiveEnabled = false, version = Number(current, "version") }, method: "PUT");
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        var trace = Guid.NewGuid().ToString("N");
        long Log(string type, int age)
        {
            var id = Yitter.IdGenerator.YitIdHelper.NextId();
            main.Db.Insertable(new AuditLog { TenantId = Store.System, Id = id, TraceId = trace, Resource = "Retention",
                CreatedAt = DateTime.UtcNow.AddDays(-age), LogType = type, StatusCode = type == "RUNTIME" ? 500 : 200 }).ExecuteCommand();
            return id;
        }
        var op = Log("OPERATION", 110);
        var runtime = Log("RUNTIME", 45);
        var keep = Log("OPERATION", 45);
        Assert.Equal(1, Number(await Call("audit/runtime-logs?level=ERROR&keyword=Retention&traceId=" + trace), "total"));
        var summary = await Call(path + "/run", method: "POST");
        Assert.True(Number(summary, "auditCount") >= 1 && Number(summary, "runtimeCount") >= 1);
        Assert.True(main.Rows<LogArchive>().Any(x => x.Id == op));
        Assert.True(main.Rows<LogArchive>().Any(x => x.Id == runtime));
        Assert.Equal(keep, main.Rows<AuditLog>().Where(x => x.TraceId == trace).Single().Id);
        Assert.Equal(0, Number(await Call(path + "/run", method: "POST"), "runtimeCount"));
    }

    [Fact]
    public async Task WaveThreeScopedMembersAndExportsPreservePhone()
    {
        await Login();
        var tenantId = Id(await CreateTenant(1, host.Password));
        await Switch(tenantId);
        var department = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "HQ", name = "HQ" }, 201));
        var manager = Id(await Call("roles", new { sortNo = 0, status = 1, code = "lead", name = "Lead", dataScope = 3,
            permissionCodes = new[] { "role.view", "role.manage", "user.view" } }, 201));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "staff", name = "Staff", dataScope = 4 }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "lead", realName = "Lead", orgId = department,
            roleIds = new[] { manager }, initialPassword = host.Password }, 201);
        var worker = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "member", realName = "Member", orgId = department,
            phone = "13912345678", initialPassword = host.Password }, 201));
        var other = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "outsider", realName = "Outside", initialPassword = host.Password }, 201));
        Token(await Call("auth/login", new { tenantId, account = "lead", password = host.Password }));
        var path = "roles/" + role;
        Assert.Equal(1, Number(await Call(path + "/candidate-users"), "total"));
        await Call(path + "/users", new { userIds = new[] { other } }, 404);
        await Call(path + "/users", new { userIds = new[] { worker } });
        var csv = await api.PostAsJsonAsync("exports/users", new { format = "csv" });
        var text = await csv.Content.ReadAsStringAsync();
        Assert.Contains("member", text);
        Assert.DoesNotContain("outsider", text);
        Assert.DoesNotContain("13912345678", text);
        Token(await Call("auth/login", new { tenantId, account = "member", password = host.Password }));
        Assert.Equal("13912345678", (await Call("account/profile"))["phone"]!.ToString());
    }

}
