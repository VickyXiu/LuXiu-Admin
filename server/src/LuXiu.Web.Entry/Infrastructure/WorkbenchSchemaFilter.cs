using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>在工作台属性上注明对象可为空，避免修改其他接口的引用模型。</summary>
public sealed class WorkbenchSchemaFilter : ISchemaFilter
{
    /// <inheritdoc/>
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type != typeof(WorkSummary) || schema.Properties is not { } properties) return;
        // OpenAPI 3.0 不支持直接在 $ref 上附加 nullable。
        foreach (var name in new[] { "taskHealth", "tenantPackage" })
            if (properties.TryGetValue(name, out var field) && field is OpenApiSchemaReference)
                properties[name] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object | JsonSchemaType.Null,
                    AllOf = [field]
                };
    }
}
