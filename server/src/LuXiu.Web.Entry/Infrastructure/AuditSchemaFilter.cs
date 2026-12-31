using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>审计字段文档配置。</summary>
public sealed class AuditSchemaFilter : ISchemaFilter
{
    /// <summary>标记由服务端填写的只读审计字段。</summary>
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema.Properties == null) return;
        void ReadOnly(params ReadOnlySpan<string> fields)
        {
            foreach (var field in fields)
                if (schema.Properties.TryGetValue(field, out var definition) && definition is OpenApiSchema property)
                    property.ReadOnly = true;
        }
        if (context.Type == typeof(AuditLog) || context.Type == typeof(OnlineUser))
            ReadOnly("browser", "operatingSystem", "ipRegion", "isIntranet", "tenantName");
        if (context.Type == typeof(OnlineUser))
            ReadOnly("ip");
        if (context.Type == typeof(ScheduledTaskLog))
            ReadOnly("tenantName");
        if (context.Type == typeof(Parameter) || context.Type == typeof(EffectiveParameter))
            ReadOnly("optionLabels");
        if (typeof(EntityBase).IsAssignableFrom(context.Type))
            ReadOnly("createdByType", "updatedByType");
    }
}
