using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WaveFourBoundReportsRespectGrantsAndRanges(int kind)
    {
        await Login();
        var tenantId = Id(await CreateTenant(kind, host.Password));
        var other = Id(await CreateTenant());
        await Switch(tenantId);
        var catalog = (await Call("report-datasets?pageSize=100"))["items"]!.AsArray();
        var ids = new Dictionary<string, string>();
        foreach (var key in new[] { "organization", "files", "notices" })
        {
            var dataset = catalog.Single(x => x!["code"]!.ToString() == key)!;
            ids[key] = Id(dataset);
            await Call("report-datasets/" + Id(dataset) + "/grants", new { tenantIds = new[] { tenantId } }, method: "PUT");
        }
        await Switch(other);
        var inherited = (await Call("reports/options"))["datasets"]!.AsArray();
        Assert.All(ids, entry => Assert.Contains(inherited, row => Id(row!) == entry.Value && row!["code"]!.ToString() == entry.Key));
        Assert.All((await Call("report-datasets"))["items"]!.AsArray(), row => Assert.False(row!["isOverridden"]!.GetValue<bool>()));
        await Switch(tenantId);
        var admin = api.DefaultRequestHeaders.Authorization;
        var east = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "east", name = "=Eastern" }, 201));
        var west = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "west", name = "Western" }, 201));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "branch", name = "Branch", dataScope = 3,
            permissionCodes = new[] { "report.view", "user.view", "notice.view", "notice.create", "file.view", "file.upload", "print.view" } }, 201));
        async Task<string> Staff(string account, string orgId, string roleId) => Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account,
            orgId, realName = account, roleIds = new[] { roleId }, initialPassword = host.Password }, 201));
        var target = await Staff("eastern", east, role);
        await Staff("western", west, role);
        var limited = Id(await Call("roles", new { sortNo = 0, status = 1, code = "restricted", name = "Restricted", dataScope = 1,
            permissionCodes = new[] { "report.view", "print.view" } }, 201));
        await Staff("readonly", west, limited);
        var split = Id(await Call("roles", new { sortNo = 0, status = 1, code = "dual", name = "Mixed rights", dataScope = 1,
            permissionCodes = new[] { "report.view", "file.view", "user.view" },
            permissionScopes = new[] {
                new { permissionCode = "report.view", dataScope = 5, customOrgIds = new[] { east } },
                new { permissionCode = "file.view", dataScope = 5, customOrgIds = new[] { west } }
            } }, 201));
        await Staff("analyst", west, split);
        async Task Use(string account) => Token(await Call("auth/login", new { tenantId, account, password = host.Password }));
        async Task<string> Definition(string key, object config) => "reports/" + Id(await Call("reports", new
        {
            status = 1, datasetId = ids[key], code = key, name = key, configJson = JsonSerializer.Serialize(config)
        }, 201));
        var staff = await Definition("organization", new { groupBy = new[] { "department", "role" }, metrics = new[] { "count" } });
        var files = await Definition("files", new { groupBy = new[] { "department" }, aggregates = new object[] {
            new { function = "count" }, new { function = "sum", field = "storageBytes", alias = "bytes" },
            new { function = "avg", field = "storageBytes" }, new { function = "min", field = "storageBytes" },
            new { function = "max", field = "storageBytes" } }, sort = new { key = "bytes", direction = "DESC" } });
        var notices = await Definition("notices", new { groupBy = new[] { "status" }, metrics = new[] { "count", "readCount", "recipientCount", "readRate" } });
        await Call(files + "/query", new { groupBy = new[] { "storedKey" } }, 400);
        await Call(files + "/query", new { filters = new { unknown = "x" } }, 400);
        await Call(files + "/query", new { filters = new { state = "DELETED" } }, 400);
        var empty = await Call(staff + "/query", new { groupBy = Array.Empty<string>(), metrics = new[] { "count" },
            filters = new { department = "None" } });
        Assert.Equal(0, Number(Assert.Single(empty["rows"]!.AsArray())!, "count"));
        await OverridePolicy("report.max_dimensions", "1");
        await Call(staff + "/query", new { }, 400);
        await OverridePolicy("report.max_dimensions", "2");
        await OverridePolicy("notice.publish_mode", "DIRECT");
        await Use("eastern");
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Welcome", content = "Hi", audienceType = "USER", audienceIds = new[] { target } }, 201);
        await UploadForm("files/upload", [1,2,3], "one.txt", "bizType", "office", 201);
        await UploadForm("files/upload", [1,2,3,4,5], "two.txt", "bizType", "office", 201);
        await Use("western");
        await UploadForm("files/upload", new byte[20], "west.txt", "bizType", "office", 201);
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "West", content = "Welcome", audienceType = "ALL" }, 201);
        api.DefaultRequestHeaders.Authorization = admin;
        await Call("notices/" + Id(draft) + "/publish", Revision(draft));
        var page = await Call(files + "/query", new { pageSize = 1 });
        Assert.Equal(2, Number(page, "total"));
        Assert.Equal("Western", page["rows"]![0]!["department"]!.ToString());
        Assert.Equal(28, Number(page["summary"]!, "bytes"));
        Assert.Equal(0, Number(await Call(files + "/query", new { filters = new { state = "TRASHED" } }), "total"));
        var layoutJson = Hiprint(HiprintText("tenant.name"), new
        {
            printElementType = new { type = "table", title = "明细" },
            options = new { field = "rows", top = 50, left = 10, width = 300, height = 80,
                columns = new[] { new[] { new { title = "组织", field = "department", width = 120 } } } }
        });
        var template = "print-templates/" + Id(await Call("print-templates", new { paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "filetable", name = "Files", layoutJson,
            binding = new { type = "report", reportId = files.Split('/')[1] } }, 201));
        Assert.Equal(0, Number(await Call(template + "/record-options"), "total"));
        await Call(template + "/publish", method: "POST");
        async Task<string> RecordOptionsFor(string type)
        {
            var item = await Call("print-templates", new
            {
                paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "options_" + type, name = type,
                layoutJson = Hiprint(HiprintText("tenant.name")), binding = new { type }
            }, 201);
            return $"print-templates/{Id(item)}/record-options";
        }
        var fileOptions = await RecordOptionsFor("file");
        var noticeOptions = await RecordOptionsFor("notice");
        await OverridePolicy("report.max_export_rows", "1");
        Assert.Equal(1, Number(await Call("reports/limits"), "maxExportRows"));
        await Call(files + "/export", new { format = "csv" }, 400);
        await Use("eastern");
        Assert.Equal(2, Number(await Call(fileOptions + "?keyword=.txt&pageSize=1"), "total"));
        Assert.Equal(0, Number(await Call(fileOptions + "?keyword=west"), "total"));
        Assert.Equal(Id(draft), Assert.Single((await Call(noticeOptions))["items"]!.AsArray())!["value"]!.GetValue<string>());
        Assert.Equal(0, Number(await Call(noticeOptions + "?keyword=West"), "total"));
        await Call("notices/mine/" + Id(draft));
        var reach = (await Call(notices + "/query", new { }))["rows"]!.AsArray();
        Assert.Equal(1, Number(Assert.Single(reach)!, "readCount"));
        Assert.Equal(100, Number(reach[0]!, "readRate"));
        var row = Assert.Single((await Call(files + "/query", new { }))["rows"]!.AsArray())!;
        Assert.Equal(2, Number(row, "count"));
        Assert.Equal(8, Number(row, "bytes"));
        Assert.Equal(4, Number(row, "avg_storageBytes"));
        Assert.Equal(3, Number(row, "min_storageBytes"));
        Assert.Equal(5, Number(row, "max_storageBytes"));
        var orgs = await Call(staff + "/query", new { filters = new { status = "ENABLED" } });
        Assert.Equal("Branch", Assert.Single(orgs["rows"]!.AsArray())!["role"]!.ToString());
        foreach (var action in new[] { "/render", "/preview" })
        {
            var rendered = await Call(template + action, new { query = new { filters = new { bizType = "office" } } });
            Assert.Equal(layoutJson, rendered["layoutJson"]!.ToString());
            var data = rendered["printData"]!;
            Assert.Equal("=Eastern", Assert.Single(data["rows"]!.AsArray())!["department"]!.ToString());
            Assert.Equal(8, Number(data["summary"]!, "bytes"));
            Assert.DoesNotContain("Western", data.ToJsonString());
        }
        using var csv = await api.PostAsJsonAsync(files + "/export", new { format = "csv", columns = new[] { "department", "bytes" } });
        csv.EnsureSuccessStatusCode();
        var content = Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync());
        Assert.Contains("\"'=Eastern\",\"8\"", content);
        Assert.DoesNotContain("Western", content);
        Language("en-US");
        using var states = await api.PostAsJsonAsync(files + "/export", new { format = "csv",
            groupBy = new[] { "state" }, metrics = new[] { "count" }, sort = new { key = "count", direction = "DESC" } });
        states.EnsureSuccessStatusCode();
        Assert.Contains("\"Available\",\"2\"", await states.Content.ReadAsStringAsync());
        Language("zh-CN");
        using var bulletin = await api.PostAsJsonAsync(notices + "/export", new { format = "csv",
            groupBy = Array.Empty<string>(), metrics = Array.Empty<string>(), columns = new[] { "status", "noticeType", "priority" } });
        bulletin.EnsureSuccessStatusCode();
        Assert.Contains("\"已发布\",\"行政通知\",\"普通\"", await bulletin.Content.ReadAsStringAsync());
        await Use("analyst");
        Assert.Equal(0, Number(await Call(files + "/query", new { }), "total"));
        Assert.Equal("=Eastern", Assert.Single((await Call(staff + "/query", new { }))["rows"]!.AsArray())!["department"]!.ToString());
        await Use("readonly");
        await Call(fileOptions, status: 403);
        await Call(noticeOptions, status: 403);
        await Call(staff + "/query", new { }, 403);
        await Call(files + "/export", new { }, 403);
        await Call(notices + "/query", new { }, 403);
        await Call(template + "/render", new { }, 403);
        api.DefaultRequestHeaders.Authorization = admin;
        await Call("report-datasets/" + ids["files"] + "/grants", new { tenantIds = Array.Empty<string>() }, method: "PUT");
        await Call(template + "/render", new { }, 403);
    }

    [Fact]
    public async Task WaveFourMinimalTransferAndNoticeOptions()
    {
        var tenantId = Id(await NewOwner());
        await OverridePolicy("notice.attachment_source", "DIRECT");
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "forward", name = "Forward", dataScope = 3,
            permissionCodes = new[] { "file.transfer", "notice.create" } }, 201));
        async Task<(string Org, string User)> Create(string account)
        {
            var orgId = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = account, name = account }, 201));
            var user = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = account, orgId,
                roleIds = new[] { role }, initialPassword = host.Password }, 201);
            return (orgId, Id(user));
        }
        var east = await Create("eastward");
        await Create("westward");
        Token(await Call("auth/login", new { tenantId, account = "eastward", password = host.Password }));
        await Call("users", status: 403);
        var defaults = await Call("notices/draft-defaults");
        Assert.Equal("DIRECT", defaults["attachmentSource"]!.ToString());
        var options = await Call("files/transfer-options");
        var user = Assert.Single(options["users"]!.AsArray())!;
        Assert.Equal(east.User, Id(user));
        Assert.Equal("eastward", user["username"]!.ToString());
        Assert.Equal(4, user.AsObject().Count);
        Assert.Equal(east.Org, Id(Assert.Single(options["orgs"]!.AsArray())!));
    }

    [Fact]
    public async Task WaveFourPrintUsesFrozenBindingAndProtectsHistory()
    {
        var tenantId = Id(await NewOwner(2));
        var admin = api.DefaultRequestHeaders.Authorization;
        var orgId = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "dept", name = "Office" }, 201));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "printers", name = "Printers", dataScope = 3,
            permissionCodes = new[] { "print.view", "user.view" } }, 201));
        var person = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "author", orgId, realName = "<b>Lee</b>",
            roleIds = new[] { role }, initialPassword = host.Password }, 201));
        var otherOrg = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "else", name = "Other" }, 201));
        var other = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "other", orgId = otherOrg, realName = "Other", initialPassword = host.Password }, 201));
        var limits = await Call("print-templates/limits");
        Assert.True(Number(limits, "maxWidth") > 0);
        var layoutJson = Hiprint(HiprintText("actor.name"), HiprintText("realName"));
        var template = new { paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "profile", name = "Card", layoutJson, binding = new { type = "user" } };
        var path = "print-templates/" + Id(await Call("print-templates", template, 201));
        var options = path + "/record-options";
        var page1 = await Call(options + "?page=1&pageSize=1");
        var page2 = await Call(options + "?page=2&pageSize=1");
        Assert.Equal(3, Number(page1, "total"));
        Assert.Equal(3, Number(page2, "total"));
        Assert.NotEqual(Assert.Single(page1["items"]!.AsArray())!["value"]!.ToString(),
            Assert.Single(page2["items"]!.AsArray())!["value"]!.ToString());
        Assert.Empty((await Call(options + "?page=4&pageSize=1"))["items"]!.AsArray());
        await Call(options + "?page=0", status: 400);
        await Call(options + "?pageSize=0", status: 400);
        await Call(options + "?versionId=1", status: 409);
        var request = new { recordId = person };
        var preview = await Call(path + "/preview", new { recordId = person, sampleData = new { realName = "Test" } });
        Assert.Equal("Test", preview["printData"]!["realName"]!.ToString());
        Assert.Equal("author", preview["printData"]!["account"]!.ToString());
        await Call(path + "/preview", new { recordId = person, query = new { } }, 400);
        await Call(path + "/render", request, 409);
        await Call(path + "/publish", method: "POST");
        await Call(path, new { paperSize = "A4", orientation = "PORTRAIT", status = 1, version = 1, code = "profile", name = "Department", layoutJson = Hiprint(HiprintText("name")),
            binding = new { type = "org" } }, method: "PUT");
        var version = Id((await Call(path + "/versions"))["items"]![0]!);
        var snapshot = options + "?versionId=" + version;
        var org = Assert.Single((await Call(options + "?keyword=dept"))["items"]!.AsArray())!;
        Assert.Equal(orgId, org["value"]!.GetValue<string>());
        Assert.Contains("Office", org["label"]!.ToString());
        Token(await Call("auth/login", new { tenantId, account = "other", password = host.Password }));
        await Call(snapshot, status: 403);
        Token(await Call("auth/login", new { tenantId, account = "author", password = host.Password }));
        await Call(options, status: 403);
        var records = await Call(snapshot);
        Assert.Equal(1, Number(records, "total"));
        var selected = Assert.Single(records["items"]!.AsArray())!;
        Assert.Equal(2, selected.AsObject().Count);
        Assert.Equal(person, selected["value"]!.GetValue<string>());
        Assert.Contains("Lee", selected["label"]!.ToString());
        Assert.DoesNotContain(person, selected["label"]!.ToString());
        Assert.Equal(0, Number(await Call(snapshot + "&keyword=other"), "total"));
        Assert.Equal(1, Number(await Call(snapshot + "&keyword=%20author%20"), "total"));
        var allowed = await Call("print-templates/bindings");
        var source = Assert.Single(allowed.AsArray())!;
        Assert.Equal("user", source["type"]!.ToString());
        Assert.DoesNotContain("password", source.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        var first = await Call(path + "/render", request);
        Assert.Equal("user", first["binding"]!["type"]!.ToString());
        Assert.Equal(layoutJson, first["layoutJson"]!.ToString());
        Assert.Equal("&lt;b&gt;Lee&lt;/b&gt;", first["printData"]!["realName"]!.ToString());
        Assert.DoesNotContain("password", first.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Null(first["html"]);
        await Call(path + "/preview", new { recordId = orgId }, 403);
        await Call(path + "/render", new { recordId = other }, 404);
        api.DefaultRequestHeaders.Authorization = admin;
        await Call(path + "/publish", method: "POST");
        Assert.Equal(person, Assert.Single((await Call(snapshot + "&keyword=author"))["items"]!.AsArray())!["value"]!.GetValue<string>());
        Assert.Equal("Office", (await Call(path + "/render", new { recordId = orgId }))["printData"]!["name"]!.ToString());
        var previous = new { recordId = person, versionId = first["versionId"]!.ToString() };
        Assert.Equal(1, Number(await Call(path + "/render", previous), "publishedVersion"));
        Assert.Equal("RETIRED", (await Call(path + "/retire", method: "POST"))["lifecycle"]!.ToString());
        await Call(snapshot, status: 409);
        await Call(path + "/render", previous, 409);
        await Call(path + "/publish", status: 409, method: "POST");
        await Call(path, template, 409, "PUT");
        await Call(path, status: 409, method: "DELETE");
        Assert.Equal(2, Number(await Call(path + "/versions"), "total"));
    }

    [Fact]
    public async Task WaveFourNoticeAndFileBindingsAndPrintLimits()
    {
        await NewOwner();
        await OverridePolicy("print.max_elements", "1");
        Assert.Equal(1, Number(await Call("print-templates/limits"), "maxElements"));
        await Call("print-templates", new { paperSize = "A4", orientation = "PORTRAIT", status = 1, name = "Large", code = "large", layoutJson = Hiprint(HiprintText("a"), HiprintText("b")) }, 400);
        var note = Id(await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Training", content = "June", audienceType = "ALL" }, 201));
        var file = Id(await UploadForm("files/upload", [1,2,3], "budget.txt", "bizType", "office", 201));
        async Task<string> Bound(string type, string key)
        {
            var layoutJson = Hiprint(HiprintText(key));
            var id = Id(await Call("print-templates", new { paperSize = "A4", orientation = "PORTRAIT", status = 1, code = type, name = type, layoutJson, binding = new { type } }, 201));
            await Call("print-templates/" + id + "/publish", method: "POST");
            return "print-templates/" + id + "/render";
        }
        var n = await Bound("notice", "title");
        var f = await Bound("file", "originalName");
        var noticePath = n.Replace("/render", "/record-options");
        var filePath = f.Replace("/render", "/record-options");
        var noticeChoice = Assert.Single((await Call(noticePath + "?keyword=Train"))["items"]!.AsArray())!;
        Assert.Equal(note, noticeChoice["value"]!.GetValue<string>());
        Assert.Equal("Training", noticeChoice["label"]!.ToString());
        var fileChoice = Assert.Single((await Call(filePath + "?keyword=budget"))["items"]!.AsArray())!;
        Assert.Equal(file, fileChoice["value"]!.GetValue<string>());
        Assert.Equal("budget.txt", fileChoice["label"]!.ToString());
        var noticeVersion = Id((await Call(n.Replace("/render", "/versions")))["items"]![0]!);
        await Call(filePath + "?versionId=" + noticeVersion, status: 404);
        foreach (var english in new[] { true, false })
        {
            Language(english ? "en-US" : "zh-CN");
            foreach (var action in new[] { "/preview", "/render" })
            {
                var data = (await Call(n.Replace("/render", action), new { recordId = note }))["printData"]!;
                Assert.Equal("Training", data["title"]!.ToString());
                Assert.Equal(english ? "Administration" : "行政通知", data["noticeType"]!.ToString());
                Assert.Equal(english ? "Normal" : "普通", data["priority"]!.ToString());
                Assert.Equal(english ? "Draft" : "草稿", data["status"]!.ToString());
                var item = (await Call(f.Replace("/render", action), new { recordId = file }))["printData"]!;
                Assert.Equal(english ? "Available" : "可用", item["state"]!.ToString());
            }
        }
        var result = await Call(f, new { recordId = file });
        Assert.Equal("budget.txt", result["printData"]!["originalName"]!.ToString());
        Assert.DoesNotContain("storedKey", result.ToJsonString());
        await Call("files/" + file, method: "DELETE");
        Assert.Equal(0, Number(await Call(filePath + "?keyword=budget"), "total"));
        await Call(f, new { recordId = file }, 404);
        await NewOwner();
        await Call(noticePath, status: 404);
        await Call(n, new { recordId = note }, 404);
    }

    [Fact]
    public async Task WaveFourDirectPermissionsMatchFileOperations()
    {
        var tenantId = Id(await NewOwner());
        var admin = api.DefaultRequestHeaders.Authorization;
        var me = await Call("auth/me");
        Assert.Equal(me["permissions"]!.ToJsonString(), me["directPermissions"]!.ToJsonString());
        var fileId = Id(await UploadForm("files/upload", [65], "memo.txt", "bizType", "office", 201));
        foreach (var action in new[] { "transfer", "download", "view", "manage" })
        {
            api.DefaultRequestHeaders.Authorization = admin;
            var permission = "file." + action;
            var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = action, name = action, dataScope = 1,
                permissionCodes = new[] { permission, "notice.create" } }, 201));
            var account = "file" + action;
            await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, realName = action, roleIds = new[] { role }, initialPassword = host.Password }, 201);
            var login = await Call("auth/login", new { account, tenantId, password = host.Password });
            Token(login);
            me = await Call("auth/me");
            var direct = me["directPermissions"]!.AsArray().Select(x => x!.ToString()).ToArray();
            Assert.Equal(login["user"]!["directPermissions"]!.ToJsonString(), me["directPermissions"]!.ToJsonString());
            Assert.Contains(permission, direct);
            Assert.Equal(action == "view", direct.Contains("file.view"));
            Assert.Contains(me["permissions"]!.AsArray(), x => x!.ToString() == "file.view");
            var path = "files/" + fileId;
            if (action == "transfer") await Call(path + "/download", status: 403);
            else Assert.Equal(new byte[] { 65 }, await api.GetByteArrayAsync(path + "/download"));
            await Call("notices/preview", new { noticeType = "ADMIN", priority = "NORMAL", title = "File", content = "Attached", audienceType = "ALL",
                attachmentFileIds = new[] { fileId } }, action is "view" or "manage" ? 200 : 403);
        }
    }
}
