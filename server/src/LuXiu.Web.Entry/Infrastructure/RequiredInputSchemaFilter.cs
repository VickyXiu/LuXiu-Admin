using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>将 MVC 在记录构造参数上读取的必填约束同步到 OpenAPI。</summary>
public sealed class RequiredInputSchemaFilter : ISchemaFilter
{
    /// <inheritdoc/>
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema { Properties: { } properties } model) return;
        foreach (var parameter in context.Type.GetConstructors().SelectMany(c => c.GetParameters()))
        {
            if (parameter.Name is null || !parameter.IsDefined(typeof(RequiredAttribute), false)) continue;
            var field = JsonNamingPolicy.CamelCase.ConvertName(parameter.Name);
            if (!properties.TryGetValue(field, out var definition)) continue;
            (model.Required ??= new SortedSet<string>(StringComparer.Ordinal)).Add(field);
            if (definition is OpenApiSchema property) property.Type &= ~JsonSchemaType.Null;
        }
    }
}
