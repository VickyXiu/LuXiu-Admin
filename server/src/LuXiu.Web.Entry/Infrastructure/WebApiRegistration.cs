using System.Text.Json.Serialization;
using Microsoft.OpenApi;

/// <summary>HTTP 与接口文档配置。</summary>
public static class WebApiRegistration
{
    /// <summary>配置跨域、控制器、序列化与 Swagger 文档。</summary>
    public static void AddWebApi(this IServiceCollection services, IConfiguration cfg)
    {
        services.AddCors(options => options.AddDefaultPolicy(p => p.WithOrigins(HostConfiguration.Origins(cfg)).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Retry-After", "RateLimit-Limit", "RateLimit-Remaining", "RateLimit-Reset")));
        var zone = cfg.Zone("Json:TimeZone");
        services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
        {
            o.MultipartBodyLengthLimit = HostConfiguration.Bytes(cfg, "Multipart:MaxFileSize");
            o.MemoryBufferThreshold = cfg.Number("Multipart:FileSizeThreshold", 0);
        });
        services.AddControllers(options => options.Filters.Add<ApiGuard>())
            // MVC 默认已发现项目引用。按底座、业务的顺序各注册一次，保持跨程序集同名控制器的文档顺序。
            .ConfigureApplicationPartManager(manager =>
            {
                var defaults = manager.ApplicationParts.OfType<Microsoft.AspNetCore.Mvc.ApplicationParts.AssemblyPart>()
                    .Where(p => p.Assembly == typeof(EntityBase).Assembly || p.Assembly == typeof(AssemblyMarker).Assembly);
                foreach (var part in defaults.ToArray()) manager.ApplicationParts.Remove(part);
            })
            .AddApplicationPart(typeof(EntityBase).Assembly)
            .AddApplicationPart(typeof(LuXiu.Application.AssemblyMarker).Assembly)
            .ConfigureApiBehaviorOptions(o =>
            {
                o.SuppressMapClientErrors = true;
                o.InvalidModelStateResponseFactory = c =>
                    new JsonResult(Errors.Body(c.HttpContext, RequestLanguage.Validation(c))) { StatusCode = 400 };
            })
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.NumberHandling = JsonNumberHandling.AllowReadingFromString;
                o.JsonSerializerOptions.Converters.Add(new IdJson());
                o.JsonSerializerOptions.Converters.Add(new InstantJson(zone));
            });
        services.AddSwaggerGen(o =>
        {
            o.DescribeAllParametersInCamelCase();
            foreach (var assembly in new[] { typeof(EntityBase).Assembly, typeof(AssemblyMarker).Assembly, typeof(Program).Assembly })
                o.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml"),
                    includeControllerXmlComments: true);
            o.OperationFilter<ApiContract>();
            o.SchemaFilter<AuditSchemaFilter>();
            o.SchemaFilter<RequiredInputSchemaFilter>();
            o.SchemaFilter<WorkbenchSchemaFilter>();
            o.MapType<long>(() => new OpenApiSchema { Type = JsonSchemaType.String, Pattern = "^[0-9]+$" });
            o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer" });
            o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] });
        });
    }
}
