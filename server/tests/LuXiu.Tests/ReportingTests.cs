using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using Xunit;

public partial class ApiTests
{
    private static void AssertReportSourceFields(JsonArray sources, bool english)
    {
        Assert.Equal(ReportFields.Names.Keys, sources.Select(s => s!["value"]!.GetValue<string>()));
        foreach (var item in sources)
        {
            var source = item!.AsObject();
            var code = source["value"]!.GetValue<string>();
            var name = ReportFields.Names[code];
            Assert.Equal(english ? name.En : name.Zh, source["label"]!.GetValue<string>());
            var fields = Assert.IsType<JsonArray>(source["fields"]);
            Assert.Equal(3, source.Count);
            var keys = ReportFields.Keys(code);
            Assert.Equal(keys, fields.Select(f => f!["key"]!.GetValue<string>()));
            foreach (var (key, field) in keys.Zip(fields))
            {
                var descriptor = ReportFields.Describe(key, english);
                Assert.Equal(3, field!.AsObject().Count);
                Assert.Equal(descriptor.Label, field["label"]!.GetValue<string>());
                Assert.Equal(descriptor.Numeric, field["numeric"]!.GetValue<bool>());
            }
        }
    }

    [Theory]
    [InlineData("zh-CN", "公告与阅读", "所属组织", "组织名称（文本）")]
    [InlineData("en-US", "Notices and readership", "Organization", "Organization name (text)")]
    public async Task ReportSourcesAndOrganizationFiltersAreLocalized(string language, string notice, string org, string name)
    {
        await NewOwner();
        Language(language);
        var options = await Call("reports/options");
        var sources = options["sources"]!.AsArray();
        var catalog = await Call("report-datasets/source-options");
        Assert.True(JsonNode.DeepEquals(sources, catalog));
        AssertReportSourceFields(sources, language == "en-US");

        static Dictionary<string, string> Labels(JsonArray items)
        {
            var labels = items.ToDictionary(f => f!["key"]!.GetValue<string>(), f => f!["label"]!.GetValue<string>());
            Assert.Equal(labels.Count, labels.Values.Distinct().Count());
            Assert.DoesNotContain("组织 ID", labels.Values);
            Assert.DoesNotContain("Organization ID", labels.Values);
            return labels;
        }

        var datasets = options["datasets"]!.AsArray().ToLookup(d => d!["sourceType"]!.GetValue<string>());
        foreach (var source in sources)
        {
            var code = source!["value"]!.GetValue<string>();
            var fields = Labels(source["fields"]!.AsArray());
            Assert.Equal(org, fields["orgId"]);
            if (code != ReportDatasetSeed.Staff) Assert.Equal(name, fields["department"]);
            Assert.NotEmpty(datasets[code]);
            foreach (var dataset in datasets[code])
            {
                Assert.True(JsonNode.DeepEquals(source["fields"], dataset!["fields"]));
                var filters = Labels(dataset["filters"]!.AsArray());
                foreach (var (key, label) in fields) Assert.Equal(label, filters[key]);
            }
        }
        var rows = (await Call("report-datasets?pageSize=100"))["items"]!.AsArray();
        var staff = rows.Single(d => d!["code"]!.ToString() == "org_staff_summary")!;
        Assert.Equal("org_staff_summary", staff["sourceType"]!.ToString());
        Assert.Equal("org_staff_summary", (await Call("report-datasets/" + Id(staff)))["sourceType"]!.ToString());
        await Call("report-datasets", new { status = 1, code = "unsupported", name = "Invalid",
            sourceType = "unknown", columnsJson = "[]" }, 400);
        Assert.Equal(new[] { "files", "notices", "org_staff_summary", "organization" },
            sources.Select(s => s!["value"]!.ToString()).Order(StringComparer.Ordinal));
        Assert.Equal(notice, sources.Single(s => s!["value"]!.ToString() == "notices")!["label"]!.ToString());
        var rate = sources.Single(s => s!["value"]!.ToString() == "notices")!["fields"]!
            .AsArray().Single(f => f!["key"]!.ToString() == "readRate")!;
        Assert.Equal(language == "en-US" ? "Read rate (%)" : "阅读率（%）", rate["label"]!.ToString());
        Assert.True(rate["numeric"]!.GetValue<bool>());
    }

    [Fact]
    public async Task ReportSourceOptionsRequireDatasetManagementWithoutReportAccess()
    {
        const string path = "report-datasets/source-options";
        Assert.Equal(ErrorCodes.Unauthorized, (await Call(path, status: 401))["code"]!.ToString());
        var tenantId = Id(await NewOwner());
        var posId = await CreatePosition();
        foreach (var (account, permission) in new[] { ("viewer", "report.view"), ("catalog", "datasets.manage") })
        {
            var role = await Call("roles", new { code = account, name = account, status = 1, dataScope = 4,
                sortNo = 0, permissionCodes = new[] { permission } }, 201);
            await Call("users", new { account, realName = account, posId, roleIds = new[] { Id(role) },
                employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, status = 1, initialPassword = host.Password }, 201);
        }

        Token(await Call("auth/login", new { tenantId, account = "viewer", password = host.Password }));
        Assert.Equal(ErrorCodes.Forbidden, (await Call(path, status: 403))["code"]!.ToString());
        Token(await Call("auth/login", new { tenantId, account = "catalog", password = host.Password }));
        Assert.Equal(ErrorCodes.Forbidden, (await Call("reports/options", status: 403))["code"]!.ToString());
        foreach (var code in new[] { "zh-CN", "en-US" })
        {
            Language(code);
            AssertReportSourceFields((await Call(path)).AsArray(), code == "en-US");
        }
    }

    [Fact]
    public async Task ReportFiltersExposeLocalizedDictionaryOptions()
    {
        await NewOwner();
        Language("en-US");
        var catalog = await Call("dicts/all?codes=notice_status");
        var datasets = (await Call("reports/options"))["datasets"]!.AsArray();
        string[] Values(string source, string key)
        {
            var filters = datasets.First(d => d!["sourceType"]!.ToString() == source)!["filters"]!.AsArray();
            Assert.Single(filters, f => f!["key"]!.ToString() == "keyword");
            var options = filters.Single(f => f!["key"]!.ToString() == key)!["options"]!.AsArray();
            Assert.All(options, item => Assert.False(string.IsNullOrWhiteSpace(item!["label"]!.ToString())));
            return options.Select(item => item!["value"]!.ToString()).ToArray();
        }
        Assert.Equal(new[] { "READY", "TRASHED" }, Values("files", "state"));
        Assert.Equal(new[] { "ENABLED", "DISABLED" }, Values("org_staff_summary", "status"));
        Assert.Equal(6, catalog["notice_status"]!.AsArray().Count);
        Assert.Contains(catalog["notice_status"]!.AsArray(), item => item!["label"]!.ToString() == "Published");
        Assert.Equal(catalog["notice_status"]!.AsArray().Select(i => i!["value"]!.ToString()), Values("notices", "status"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ReportExportsAndPrintDataUseTenantLabelsWithoutChangingQueryCodes(int kind)
    {
        var tenantId = Id(await NewOwner(kind));
        var datasetId = Id((await Call("report-datasets?pageSize=100"))["items"]!.AsArray()
            .Single(d => d!["code"]!.ToString() == "organization")!);
        await Call($"report-datasets/{datasetId}/grants", new { tenantIds = new[] { tenantId } }, method: "PUT");
        var report = await Call("reports", new { status = 1, code = "staff", name = "Staff", datasetId, configJson = "{}" }, 201);
        var path = "reports/" + Id(report);
        var person = await Call("users", new { account = "reportperson", realName = "ACTIVE", status = 1, employeeStatus = "ACTIVE",
            employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), initialPassword = host.Password }, 201);
        var filters = new { account = "reportperson", status = "ENABLED" };
        var columns = new[] { "status", "employeeStatus", "realName" };

        async Task<string> Print(string code, object binding)
        {
            var template = await Call("print-templates", new { code, name = code, binding, paperSize = "A4",
                orientation = "PORTRAIT", status = 1, layoutJson = Hiprint(HiprintText("status")) }, 201);
            var prefix = "print-templates/" + Id(template);
            await Call(prefix + "/publish", method: "POST");
            return prefix;
        }
        var single = await Print("profile", new { type = "user" });
        var table = await Print("table", new { type = "report", reportId = Id(report) });

        async Task Verify(string language, string status, string employment, string? excelLabel = null)
        {
            Language(language);
            foreach (var action in new[] { "/preview", "/render" })
            {
                var record = (await Call(single + action, new { recordId = Id(person) }))["printData"]!;
                var rows = (await Call(table + action, new { query = new { filters, columns } }))["printData"]!["rows"]!;
                foreach (var data in new[] { record, Assert.Single(rows.AsArray())! })
                {
                    Assert.Equal(status, data["status"]!.ToString());
                    Assert.Equal(employment, data["employeeStatus"]!.ToString());
                    Assert.Equal("ACTIVE", data["realName"]!.ToString());
                }
            }
            var label = excelLabel ?? employment;
            using var csv = await api.PostAsJsonAsync(path + "/export", new { filters, columns, format = "csv" });
            csv.EnsureSuccessStatusCode();
            var lines = (await csv.Content.ReadAsStringAsync()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal($"\"{status}\",\"{label}\",\"ACTIVE\"", Assert.Single(lines.Skip(1)));
            using var excel = await api.PostAsJsonAsync(path + "/export", new { filters, columns, format = "xlsx" });
            excel.EnsureSuccessStatusCode();
            using var stream = new MemoryStream(await excel.Content.ReadAsByteArrayAsync());
            IDictionary<string, object> cells = MiniExcelV2.Importers.GetOpenXmlImporter().Query(stream).Skip(1).Single();
            Assert.Equal(status, cells["A"]);
            Assert.Equal(label, cells["B"]);
            Assert.Equal("ACTIVE", cells["C"]);
        }

        await Verify("zh-CN", "启用", "在职");
        await Verify("en-US", "Enabled", "Active");
        var option = (await Call("dicts/all?codes=employee_status"))["employee_status"]!.AsArray()
            .Single(item => item!["value"]!.ToString() == "ACTIVE")!;
        await Call("content-translations", new { entityName = "SysDictData", entityId = Id(option), fieldName = "label",
            translations = new[] { new { langCode = "en-US", content = "=On staff" } } }, method: "PUT");
        await Verify("en-US", "Enabled", "=On staff", "'=On staff");
        await Verify("zh-CN", "启用", "在职");
        var row = Assert.Single((await Call(path + "/query", new { filters, columns }))["rows"]!.AsArray())!;
        Assert.Equal("ENABLED", row["status"]!.ToString());
        Assert.Equal("ACTIVE", row["employeeStatus"]!.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ReportsUseFullScopedResultForSummaryAndCsv(int kind)
    {
        await Login();
        var tenantId = Id(await CreateTenant(kind, host.Password));
        var other = Id(await CreateTenant());
        var builtin = (await Call("report-datasets?keyword=org_staff_summary"))["items"]![0]!;
        await Call("report-datasets/" + Id(builtin), status: 409, method: "DELETE");
        Assert.DoesNotContain((await Call("report-datasets/tenant-options")).AsArray(), x => Id(x!) == tenantId);
        await Switch(tenantId);
        var defaults = (await Call("reports/options"))["datasets"]!.AsArray();
        Assert.Contains(defaults, d => d!["code"]!.ToString() == builtin["code"]!.ToString() && Id(d) == Id(builtin));
        var dataset = await Call("report-datasets", new { status = 1, code = "staff" + tenantId, name = "Staff", sourceType = "org_staff_summary", columnsJson = "[]" }, 201);
        var datasetId = Id(dataset);
        var path = "report-datasets/" + datasetId;
        await Call(path + "/grants", new { tenantIds = new[] { "1" } }, 400, "PUT");
        await Call(path + "/grants", new { tenantIds = new[] { tenantId, tenantId } }, method: "PUT");
        Assert.Equal(tenantId, Assert.Single((await Call(path))["grantedTenantIds"]!.AsArray())!.ToString());
        await Switch(other);
        var body = new { status = 1, code = "staff", name = "Staff", datasetId, configJson = "{}" };
        await Call("reports", body, 403);
        await Switch(tenantId);
        await Call("report-datasets");
        var north = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "north", name = "=North" }, 201));
        var south = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "south", name = "South" }, 201));
        var role = await Call("roles", new { sortNo = 0, status = 1, code = "analytics", name = "Analytics", dataScope = 5,
            customOrgIds = new[] { north }, permissionCodes = new[] { "report.view", "user.view" } }, 201);
        foreach (var (account, orgId, status) in new[] { ("manager", north, 1), ("sales", north, 2), ("support", south, 1) })
            await Call("users", new { employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account, orgId, realName = account, status,
                roleIds = new[] { Id(role) }, initialPassword = host.Password }, 201);
        var report = await Call("reports", body, 201);
        var reportPath = "reports/" + Id(report);
        var totals = await Call(reportPath + "/query", new { pageSize = 1 });
        Assert.Single(totals["rows"]!.AsArray());
        Assert.Equal(4, Number(totals["summary"]!, "totalAccounts"));
        Assert.Equal(3, Number(totals["summary"]!, "deptCount"));
        Assert.Equal(3, Number(totals["summary"]!, "enabledAccounts"));
        Assert.Equal(1, Number(totals["summary"]!, "disabledAccounts"));
        Assert.Equal(1, Number((await Call(reportPath + "/query", new { filters = new { keyword = "South", status = 1 } }))["summary"]!, "totalAccounts"));
        var prior = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { account = "manager", tenantId, password = host.Password }));
        var options = await Call("reports/options");
        Assert.Equal(north, Id(Assert.Single(options["orgs"]!.AsArray())!));
        Assert.Contains(options["datasets"]!.AsArray(), d => Id(d!) == datasetId);
        await Call("reports", body, 403);
        var scoped = await Call(reportPath + "/query", new { });
        Assert.Equal(2, Number(scoped["summary"]!, "totalAccounts"));
        Assert.Equal(2, Number(scoped["rows"]![0]!, "activeEmployees"));
        Assert.Equal(0, Number(await Call(reportPath + "/query", new { filters = new { orgId = south } }), "total"));
        var excel = await api.PostAsJsonAsync(reportPath + "/export", new { });
        excel.EnsureSuccessStatusCode();
        Assert.Equal(LuXiu.Core.Workbooks.Excel, excel.Content.Headers.ContentType!.MediaType);
        var csv = await api.PostAsJsonAsync(reportPath + "/export", new { format = "csv" });
        csv.EnsureSuccessStatusCode();
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        Assert.Contains("'=North", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("South", Encoding.UTF8.GetString(bytes));
        api.DefaultRequestHeaders.Authorization = prior;
        await Switch(other);
        await Call(reportPath, status: 404);
        await Switch(tenantId);
        await Call(path + "/grants", new { tenantIds = Array.Empty<string>() }, method: "PUT");
        await Call(reportPath + "/query", new { }, 403);
        await Call(reportPath + "/export", new { }, 403);
    }

    [Fact]
    public async Task PrintDraftDoesNotAlterPublishedVersion()
    {
        await Login();
        var a = Id(await CreateTenant(2));
        var b = Id(await CreateTenant());
        await Switch(a);
        var template = await Call("print-templates", new { paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "order", name = "Order",
            layoutJson = Hiprint(HiprintText("buyer")) }, 201);
        var path = "print-templates/" + Id(template);
        var preview = await Call(path + "/preview", new { sampleData = new { buyer = "John" } });
        Assert.Equal("John", preview["printData"]!["buyer"]!.ToString());
        Assert.Equal(template["layoutJson"]!.ToString(), preview["layoutJson"]!.ToString());
        Assert.NotEmpty(preview["printData"]!["tenant"]!["name"]!.ToString());
        Assert.NotEmpty(preview["printData"]!["actor"]!["name"]!.ToString());
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", preview["printData"]!["system"]!["date"]!.ToString());
        var layout = Hiprint(HiprintText("qty"));
        var draft = await Call(path + "/preview", new { layoutJson = layout, sampleData = new { qty = 4, rows = new[] { new { label = "<b>" } } } });
        Assert.Equal(layout, draft["layoutJson"]!.ToString());
        Assert.Equal(4, Number(draft["printData"]!, "qty"));
        Assert.Equal("&lt;b&gt;", draft["printData"]!["rows"]![0]!["label"]!.ToString());
        await Call(path + "/preview", new { layoutJson = "broken" }, 400);
        Assert.Equal(1, Number(await Call(path + "/publish", method: "POST"), "publishedVersion"));
        var updated = new { paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "order", name = "Order", layoutJson = layout, version = 1 };
        await Call(path, updated, method: "PUT");
        await Call(path, updated, 409, "PUT");
        await Call(path + "/publish", method: "POST");
        var history = await Call(path + "/versions");
        Assert.Equal(2, Number(history, "total"));
        Assert.Equal(layout, (await Call(path + "/render", new { }))["layoutJson"]!.ToString());
        var previous = await Call(path + "/render", new { versionId = Id(history["items"]![1]!) });
        Assert.Equal(template["layoutJson"]!.ToString(), previous["layoutJson"]!.ToString());
        Assert.Equal(template["layoutJson"]!.ToString(), history["items"]![1]!["layoutJson"]!.ToString());
        await Switch(b);
        await Call(path + "/preview", new { }, 404);
        await Call(path + "/render", new { }, 404);
        await Call(path + "/versions", status: 404);
        await Call(path + "/publish", status: 404, method: "POST");
        await Switch(a);
        await Call(path, method: "DELETE");
        await Call(path, status: 404);
    }
}
