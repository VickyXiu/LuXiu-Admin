using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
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
        var taskTenant = schemas["ScheduledTaskLog"]!["properties"]!["tenantName"]!;
        Assert.Equal("string", taskTenant["type"]!.ToString());
        Assert.True(taskTenant["nullable"]!.GetValue<bool>());
        Assert.True(taskTenant["readOnly"]!.GetValue<bool>());
        foreach (var name in new[] { "createdByType", "updatedByType" })
        {
            var field = schemas["Tenant"]!["properties"]![name]!;
            Assert.True(field["readOnly"]!.GetValue<bool>());
            Assert.Contains("OPEN_API", field["description"]!.ToString());
            Assert.Null(schemas["TenantInput"]!["properties"]![name]);
        }
    }
}
