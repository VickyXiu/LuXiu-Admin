using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task SwaggerDescribesReportSourceFieldsSeparatelyFromFilterOptions()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var paths = document["paths"]!;
        var schemas = document["components"]!["schemas"]!;
        var catalog = paths["/api/v1/report-datasets/source-options"]!["get"]!;
        Assert.Contains("datasets.manage", catalog["description"]!.ToString());
        Assert.Equal("#/components/schemas/ReportSourceOptionArrayResult",
            catalog["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        var reports = paths["/api/v1/reports/options"]!["get"]!;
        Assert.Equal("#/components/schemas/ReportOptionsResult",
            reports["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        Assert.Equal("#/components/schemas/ReportOptions", schemas["ReportOptionsResult"]!["properties"]!["data"]!["$ref"]!.ToString());
        foreach (var (model, property) in new[] { ("ReportSourceOptionArrayResult", "data"), ("ReportOptions", "sources") })
        {
            var sources = schemas[model]!["properties"]![property]!;
            Assert.Equal("array", sources["type"]!.ToString());
            Assert.Equal("#/components/schemas/ReportSourceOption", sources["items"]!["$ref"]!.ToString());
        }
        var source = schemas["ReportSourceOption"]!["properties"]!;
        Assert.Equal(new[] { "fields", "label", "value" },
            schemas["ReportSourceOption"]!["required"]!.AsArray().Select(p => p!.ToString()).Order());
        Assert.Equal("string", source["value"]!["type"]!.ToString());
        Assert.Equal("string", source["label"]!["type"]!.ToString());
        Assert.Equal("#/components/schemas/ReportField", source["fields"]!["items"]!["$ref"]!.ToString());
        var field = schemas["ReportField"]!["properties"]!;
        Assert.Equal("string", field["key"]!["type"]!.ToString());
        Assert.Equal("string", field["label"]!["type"]!.ToString());
        Assert.Equal("boolean", field["numeric"]!["type"]!.ToString());
        Assert.Equal("#/components/schemas/ReportFilterOption",
            schemas["ReportFilter"]!["properties"]!["options"]!["items"]!["$ref"]!.ToString());
        Assert.Equal(new[] { "label", "value" },
            schemas["ReportFilterOption"]!["properties"]!.AsObject().Select(p => p.Key).Order());
    }

    [Fact]
    public async Task PrintRecordOptionsCatalogDocumentsPrintViewAndBothTitles()
    {
        await Login();
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            Language(language);
            var entries = (await Call("ops/interface-docs")).AsArray().SelectMany(g => g!["items"]!.AsArray());
            var entry = Assert.Single(entries, d => d!["path"]!.ToString() == "/api/v1/print-templates/{id}/record-options")!;
            Assert.Equal("print.view", Assert.Single(entry["permissions"]!.AsArray())!.ToString());
            if (language == "en-US") Assert.Equal("Search printable business records", entry["summary"]!.ToString());
            else Assert.Contains("业务记录", entry["summary"]!.ToString());
        }
    }

    [Fact]
    public async Task SwaggerIncludesChineseDocumentationAcrossAllAssemblies()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        foreach (var path in document["paths"]!.AsObject())
        foreach (var (verb, operation) in path.Value!.AsObject())
        {
            if (verb is "get" or "post" or "put" or "delete" or "patch")
                Assert.Matches(@"[\u4e00-\u9fff]", operation!["summary"]?.ToString() ?? "");
        }

        var schemas = document["components"]!["schemas"]!;
        foreach (var model in new[] { "Tenant", "TenantInput", "LoginRequest" })
            Assert.Matches(@"[\u4e00-\u9fff]", schemas[model]!["description"]?.ToString() ?? "");

        Assert.Contains("登录账号", schemas["LoginRequest"]!["properties"]!["account"]!["description"]!.ToString());
        var recordOptions = document["paths"]!["/api/v1/print-templates/{id}/record-options"]!["get"]!;
        var names = recordOptions["parameters"]!.AsArray().Select(p => p!["name"]!.ToString()).ToArray();
        foreach (var parameter in new[] { "id", "versionId", "keyword", "page", "pageSize" })
            Assert.Contains(parameter, names);
        var option = schemas["PrintRecordOption"]!;
        foreach (var property in new[] { "value", "label" })
        {
            Assert.Equal("string", option["properties"]![property]!["type"]!.ToString());
            Assert.Contains(option["required"]!.AsArray(), p => p!.ToString() == property);
            Assert.False(option["properties"]![property]!["nullable"]?.GetValue<bool>() == true);
        }
        foreach (var model in new[] { "ScheduledTaskLog", "ExpiryDelivery" })
        {
            var tenantName = schemas[model]!["properties"]!["tenantName"]!;
            Assert.Equal("string", tenantName["type"]!.ToString());
            Assert.True(tenantName["nullable"]!.GetValue<bool>());
            Assert.True(tenantName["readOnly"]!.GetValue<bool>());
        }
        foreach (var name in new[] { "createdByType", "updatedByType" })
        {
            var field = schemas["Tenant"]!["properties"]![name]!;
            Assert.True(field["readOnly"]!.GetValue<bool>());
            Assert.Contains("OPEN_API", field["description"]!.ToString());
            Assert.Null(schemas["TenantInput"]!["properties"]![name]);
        }
    }
}
