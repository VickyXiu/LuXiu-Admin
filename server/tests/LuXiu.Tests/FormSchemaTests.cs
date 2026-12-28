using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task FormSchemaAllowsEmptyDraftAndPreservesOptionalAndValidSpans()
    {
        await Login();
        const string fields = """
            [{"key":"a","span":1},{"key":"b","span":12},{"key":"c","span":24},{"key":"d"},{"key":"e","span":null}]
            """;
        var input = new { code = "gridwidth", name = "分栏", status = 1, schemaJson = fields };
        var created = await Call("form-schemas", input, 201);
        var path = $"form-schemas/{Id(created)}";
        Assert.Equal(fields, created["schemaJson"]!.ToString());
        var published = await Call(path + "/publish", method: "POST");
        Assert.Equal(1, Number(published, "publishedVersion"));
        foreach (var json in new[] { "[]", fields })
        {
            var draft = await Call(path, new { input.code, input.name, input.status, schemaJson = json, version = Rev(published) },
                method: "PUT");
            Assert.Equal(json, draft["schemaJson"]!.ToString());
            published = await Call(path + "/publish", method: "POST");
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), await Call($"{OaDefs}/forms/{Id(created)}/fields")));
        }
        Assert.Equal(3, Number(published, "publishedVersion"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("25")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("12.0")]
    [InlineData("\"12\"")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("[]")]
    [InlineData("{}")]
    public async Task FormSchemaRejectsBadSpansOnCreateUpdateAndPublishWithoutChangingStoredVersions(string raw)
    {
        await Login();
        var code = "grid" + Guid.NewGuid().ToString("N")[..10];
        var invalid = $$"""[{"key":"a","span":12},{"key":"b","span":{{raw}}}]""";
        var input = new { code, name = "分栏", status = 1, schemaJson = invalid };
        var create = await Call("form-schemas", input, 400);
        Assert.Equal(ErrorCodes.DocumentInvalid, create["code"]!.ToString());
        Assert.Equal(0, Number(await Call("form-schemas?keyword=" + code), "total"));

        const string valid = """[{"key":"a","span":12}]""";
        var row = await Call("form-schemas", input with { schemaJson = valid }, 201);
        var path = $"form-schemas/{Id(row)}";
        await Call(path + "/publish", method: "POST");
        var beforeUpdate = await Call(path);
        Assert.Equal(valid, beforeUpdate["schemaJson"]!.ToString());
        Assert.Equal(1, Number(beforeUpdate, "publishedVersion"));
        var update = await Call(path, new { input.code, input.name, input.status, input.schemaJson, version = Rev(beforeUpdate) },
            400, "PUT");
        Assert.Equal(ErrorCodes.DocumentInvalid, update["code"]!.ToString());
        Assert.True(JsonNode.DeepEquals(beforeUpdate, await Call(path)));

        // 模拟校验上线前已保存的非法草稿，发布失败后原快照和版本号均须保持不变。
        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<Database>().Main;
        var draft = store.Get<FormSchema>(long.Parse(Id(row)));
        draft.SchemaJson = invalid;
        store.Save(draft, draft.Version);
        var beforePublish = await Call(path);
        var publish = await Call(path + "/publish", status: 400, method: "POST");
        Assert.Equal(ErrorCodes.DocumentInvalid, publish["code"]!.ToString());
        Assert.True(JsonNode.DeepEquals(beforePublish, await Call(path)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(valid), await Call($"{OaDefs}/forms/{Id(row)}/fields")));
    }
}
