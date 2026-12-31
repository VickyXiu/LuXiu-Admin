using System.Text;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task UserImportsRequireAnExplicitEnabledPrimaryPosition()
    {
        await NewOwner();
        var posId = await CreatePosition("ENG");
        var user = await Call("users", new { account = "existing", realName = "Original", status = 1,
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId }, 201);
        await Call("positions", new { code = "OFF", name = "Inactive", status = 2, sortNo = 0 }, 201);
        var preview = await Csv("users", "existing,Changed,,,,,ACTIVE,FULL_TIME,1,0\r\n" +
            "empty,Empty,,|ENG,,,ACTIVE,FULL_TIME,1,0\r\noffline,Offline,,OFF,,,ACTIVE,FULL_TIME,1,0\r\n");
        Assert.Equal(3, Number(preview["summary"]!, "errorCount"));
        Assert.Contains("posCode", preview["rows"]![0]!["reason"]!.ToString());
        await Call("org-imports/commit", new { mode = "UPSERT", skipErrors = false,
            importToken = preview["importToken"]!.ToString() }, 409);
        Assert.Equal(posId, (await Call("users/" + Id(user)))["posId"]!.ToString());
    }

    private async Task<JsonNode> Csv(string kind, string rows)
    {
        var template = await api.GetByteArrayAsync("org-imports/template?kind=" + kind);
        Assert.True(template.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        return await UploadForm("org-imports/preview", [.. template, .. Encoding.UTF8.GetBytes(rows)],
            "org.csv", "kind", kind, 200);
    }

    [Theory]
    [InlineData("zh-CN", "（必填）", "请填写 组织类型（orgType）。", "请填写 排序（sortNo）。")]
    [InlineData("en-US", " (required)", "The organization type (orgType) field is required.", "The sort order (sortNo) field is required.")]
    public async Task ExcelRequiresOrganizationTypeAndSortOnCreateAndUpdate(string language, string suffix, string typeError, string sortError)
    {
        Language(language);
        await Login();
        await Switch(Id(await CreateTenant()));
        var company = await Call("orgs", new { parentId = 0L, status = 1, code = "HQ", name = "Old", orgType = "201", sortNo = 10 }, 201);
        var branch = await Call("orgs", new { parentId = 0L, status = 1, code = "BR", name = "Branch", orgType = "401", sortNo = 20 }, 201);
        using var template = new MemoryStream(await api.GetByteArrayAsync("org-imports/template?kind=orgs&format=xlsx"));
        IDictionary<string, object> columns = MiniExcelV2.Importers.GetOpenXmlImporter().Query(template).Single();
        Assert.Equal("orgType" + suffix, columns["D"]);
        Assert.Equal("sortNo" + suffix, columns["E"]);
        var table = new System.Data.DataTable();
        foreach (var column in columns.Values) table.Columns.Add(column.ToString());
        table.Rows.Add("HQ", "Invalid change", "", " ", "1", "", "1");
        table.Rows.Add("BR", "Invalid change", "", "201", "", "", "1");
        table.Rows.Add("BAD1", "Missing type", "", "", "0", "", "1");
        table.Rows.Add("BAD2", "Missing sort", "", "301", "  ", "", "1");
        table.Rows.Add("RD", "Research", "", "401", "0", "", "1");
        using var sheet = new MemoryStream();
        MiniExcelV2.Exporters.GetOpenXmlExporter().Export(sheet, table);
        var preview = await UploadForm("org-imports/preview", sheet.ToArray(), "orgs.xlsx", "kind", "orgs", 200);
        Assert.Equal(0, Number(preview["summary"]!, "updateCount"));
        Assert.Equal(1, Number(preview["summary"]!, "createCount"));
        Assert.Equal(4, Number(preview["summary"]!, "errorCount"));
        var errors = preview["rows"]!.AsArray().Where(row => !row!["valid"]!.GetValue<bool>()).ToArray();
        Assert.Equal(new[] { typeError, sortError, typeError, sortError }, errors.Select(r => r!["reason"]!.ToString()));
        var importToken = preview["importToken"]!.ToString();
        var rejected = await Call("org-imports/commit", new { mode = "UPSERT", skipErrors = false, importToken }, 409);
        Assert.Equal(2, Number(rejected["details"]!, "rowNo"));
        Assert.Equal(typeError, rejected["details"]!["reason"]!.ToString());
        Assert.Equal(0, Number(await Call("orgs?keyword=Research"), "total"));
        var result = await Call("org-imports/commit", new { mode = "UPSERT", importToken, skipErrors = true });
        Assert.Equal(0, Number(result, "updatedCount"));
        Assert.Equal(1, Number(result, "createdCount"));
        Assert.Equal(4, result["failedRows"]!.AsArray().Count);
        Assert.Equal(0, Number(await Call("orgs?keyword=Missing"), "total"));
        foreach (var existing in new[] { company, branch })
        {
            var current = await Call("orgs/" + Id(existing));
            foreach (var key in new[] { "name", "orgType", "sortNo", "version" })
                Assert.Equal(existing[key]!.ToString(), current[key]!.ToString());
        }
        var added = Assert.Single((await Call("orgs?keyword=Research"))["items"]!.AsArray())!;
        Assert.Equal("401", added["orgType"]!.ToString());
        Assert.Equal(0, Number(added, "sortNo"));
        var update = await Csv("orgs", "HQ,Renamed,,201,0,,1\r\n");
        Assert.Equal(1, Number(await Call("org-imports/commit", new { mode = "UPSERT", skipErrors = false, importToken = update["importToken"]!.ToString() }), "updatedCount"));
        Assert.Equal(0, Number(await Call("orgs/" + Id(company)), "sortNo"));
    }

    [Fact]
    public async Task CsvPreservesQuotedTextAndSourceLineNumbersAndRejectsInvalidFiles()
    {
        await NewOwner();
        const string header = "\uFEFFcode,name,parentCode,orgType（必填）,sortNo (required),remark,status (required)\r\n";
        Task<JsonNode> Preview(byte[] bytes, int status) =>
            UploadForm("org-imports/preview", bytes, "org.csv", "kind", "orgs", status);
        var body = "RD,\"设计,研发\",,301,1,\"第一行\r\n第二行\"\"引号\"\"\",1\r\n \t \r\nWRONG,少列\r\n\r\n";
        var preview = await Preview(Encoding.UTF8.GetBytes(header + body), 200);
        Assert.Equal(1, Number(preview["summary"]!, "createCount"));
        Assert.Equal(1, Number(preview["summary"]!, "errorCount"));
        var rows = preview["rows"]!.AsArray();
        Assert.Equal(2, Number(rows[0]!, "rowNo"));
        Assert.Equal("设计,研发", rows[0]!["data"]!["name"]!.ToString());
        Assert.Equal("第一行\r\n第二行\"引号\"", rows[0]!["data"]!["remark"]!.ToString());
        Assert.Equal(5, Number(rows[1]!, "rowNo"));
        var badQuotes = await Preview(Encoding.UTF8.GetBytes(header + "A,\"未闭合,,301,1,,1"), 400);
        Assert.Equal("IMPORT_FORMAT_INVALID", badQuotes["code"]!.ToString());
        var invalidUtf8 = await Preview([.. Encoding.UTF8.GetBytes(header), 0xFF], 400);
        Assert.Equal("IMPORT_FORMAT_INVALID", invalidUtf8["code"]!.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CsvPreviewAndSingleCommit(int type)
    {
        await Login();
        var first = Id(await CreateTenant(type, host.Password));
        var second = Id(await CreateTenant());
        await Switch(first);
        var preview = await Csv("orgs", "RD,研发,HQ,301,2,部门,1\r\nHQ,总部,,301,1,,1\r\nBAD,无上级,NONE,301,0,,1\r\n");
        var summary = preview["summary"]!;
        Assert.Equal(2, Number(summary, "createCount"));
        Assert.Equal(1, Number(summary, "errorCount"));
        var token = preview["importToken"]!.ToString();
        var commit = new { mode = "UPSERT", importToken = token, skipErrors = true };
        Assert.Single((await Call("orgs/tree")).AsArray());
        await Call("org-imports/commit", new { mode = "UPSERT", skipErrors = false, importToken = token }, 409);
        await Switch(second);
        await Call("org-imports/commit", commit, 409);
        await Switch(first);
        var created = await Call("org-imports/commit", commit);
        Assert.Equal(2, Number(created, "createdCount"));
        Assert.Single(created["failedRows"]!.AsArray());
        await Call("org-imports/commit", commit, 409);
        Assert.Equal("RD", (await Call("orgs/tree")).AsArray().Single(o => o!["code"]!.ToString() == "HQ")!["children"]![0]!["code"]!.ToString());
        var cycle = await Csv("orgs", "A,甲,B,301,0,,1\r\nB,乙,A,301,0,,1\r\n");
        Assert.Equal(2, Number(cycle["summary"]!, "errorCount"));
        var posId = await CreatePosition("ENG");
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "ado", realName = "Original", initialPassword = host.Password }, 201);
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId, account = "ene", realName = "Same", initialPassword = host.Password }, 201);
        preview = await Csv("users", "lin,\"林,正\",RD,ENG,13800000000,lin@example.org,ACTIVE,FULL_TIME,1,0\r\nado,Updated,,ENG,,,ACTIVE,FULL_TIME,1,0\r\nene,Same,,ENG,,,ACTIVE,FULL_TIME,1,0\r\n" +
            "bad,Other,UNKNOWN,,,,ACTIVE,FULL_TIME,1,0\r\ndup,A,,,,,ACTIVE,FULL_TIME,1,0\r\ndup,B,,,,,ACTIVE,FULL_TIME,1,0\r\n");
        summary = preview["summary"]!;
        Assert.Equal(6, Number(summary, "total"));
        Assert.Equal(1, Number(summary, "createCount"));
        Assert.Equal(1, Number(summary, "updateCount"));
        Assert.Equal(1, Number(summary, "unchangedCount"));
        Assert.Equal(3, Number(summary, "errorCount"));
        Assert.DoesNotContain("initialPassword", preview.ToString());
        var request = new { mode = "UPSERT", importToken = preview["importToken"]!.ToString(), skipErrors = true };
        var original = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId = first, account = "owner", password = host.Password }));
        await Call("org-imports/commit", request, 409);
        api.DefaultRequestHeaders.Authorization = original;
        var result = await Call("org-imports/commit", request);
        Assert.Equal(1, Number(result, "createdCount"));
        Assert.Equal(1, Number(result, "updatedCount"));
        Assert.Equal(4, Number(result, "skippedCount"));
        Assert.Single(result["initialPasswords"]!.AsArray());
        await Call("org-imports/commit", request, 409);
        Assert.Equal("Updated", (await Call("users?keyword=ado"))["items"]![0]!["realName"]!.ToString());
        var initial = result["initialPasswords"]![0]!;
        Token(await Call("auth/login", new { tenantId = first, account = "lin", password = initial["initialPassword"]!.ToString() }));
        Assert.True((await Call("account/profile"))["mustChangePassword"]!.GetValue<bool>());
    }

    [Fact]
    public async Task CsvRollbackAndKindPermissions()
    {
        await Login();
        var tenantId = Id(await CreateTenant());
        await Switch(tenantId);
        var orgId = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "OLD", name = "Existing" }, 201));
        var preview = await Csv("orgs", "NEW,New,,301,0,,1\r\nOLD,Updated,,301,0,,1\r\n");
        var payload = new { mode = "UPSERT", skipErrors = false, importToken = preview["importToken"]!.ToString() };
        await Call("orgs/" + orgId, new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "OLD", name = "Newer", version = 0 }, method: "PUT");
        await Call("org-imports/commit", payload, 409);
        Assert.Equal(2, Number(await Call("orgs"), "total"));
        Assert.Equal("Newer", (await Call("orgs/" + orgId))["name"]!.ToString());
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "org", name = "Org", dataScope = 1,
            permissionCodes = new[] { "dept.manage" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "importer", realName = "Operator", roleIds = new[] { role },
            initialPassword = host.Password }, 201);
        Token(await Call("auth/login", new { tenantId, account = "importer", password = host.Password }));
        await Call("org-imports/template?kind=users", status: 403);
        await UploadForm("org-imports/preview", Encoding.UTF8.GetBytes("account,realName\r\n"), "people.csv", "kind", "users", 403);
        Assert.Equal(1, Number((await Csv("orgs", "A,Alpha,,301,0,,1\r\n"))["summary"]!, "createCount"));
    }
    [Fact]
    public async Task CsvOnlyOneConcurrentCommitSucceeds()
    {
        await Login();
        await Switch(Id(await CreateTenant()));
        var preview = await Csv("orgs", "DEV,Development,,301,0,,1\r\n");
        var request = new { mode = "UPSERT", skipErrors = false, importToken = preview["importToken"]!.ToString() };
        var results = await Task.WhenAll(api.PostAsJsonAsync("org-imports/commit", request),
            api.PostAsJsonAsync("org-imports/commit", request));
        Assert.Equal(new[] { 200, 409 }, results.Select(r => (int)r.StatusCode).Order());
        Assert.Equal(2, Number(await Call("orgs"), "total"));
    }
}
