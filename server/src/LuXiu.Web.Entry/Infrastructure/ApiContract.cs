using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.AspNetCore.Authorization;

/// <summary>OpenAPI 响应状态、文件流和错误模型配置。</summary>
public sealed class ApiContract(IConfiguration cfg) : IOperationFilter
{
    /// <summary>补全接口的实际响应契约。</summary>
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var action = context.ApiDescription;
        var permissions = action.ActionDescriptor.EndpointMetadata.OfType<RequirePermissionAttribute>()
            .Select(p => string.Join(" / ", p.Any)).ToArray();
        if (permissions.Length > 0)
            operation.Description = (operation.Description + "\n所需权限（组内任一） " + string.Join("，", permissions)).Trim();
        // 公告列表独立声明分页参数，文档展示普通列表初值，运行时按租户覆盖和全局参数决定。
        if (action.RelativePath == "api/v1/notices" && action.HttpMethod == "GET" &&
            operation.Parameters?.FirstOrDefault(p => p.Name == "pageSize")?.Schema is OpenApiSchema size)
            size.Default = System.Text.Json.Nodes.JsonValue.Create(Math.Min(
                ParameterSeed.Number(cfg, ParameterSeed.PageSize), ParameterSeed.Number(cfg, "pagination.max_size")));
        if (action.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            operation.Security = [];
        if (action.ActionDescriptor.EndpointMetadata.OfType<OpenScopeAttribute>().FirstOrDefault() is { } scope)
        {
            operation.Security = [];
            operation.Responses?.TryAdd("503", new OpenApiResponse { Description = "开放端点维护中" });
            operation.Description = $"签名范围 {scope.Code}。时间戳为 Unix 秒，正文摘要与签名使用十六进制。";
            operation.Parameters ??= [];
            var headers = new List<string> { "X-App-Key", "X-Timestamp", "X-Nonce", "X-Signature", "X-Key-Id" };
            if (OpenCatalogSeed.All.Single(x => x.Code == scope.Code).Payload is not ("READ" or "BINARY"))
                headers.Add("Idempotency-Key");
            foreach (var name in headers)
                operation.Parameters.Add(new OpenApiParameter
                {
                    In = ParameterLocation.Header, Name = name, Required = name != "X-Key-Id" && (name != "Idempotency-Key" || scope.Code != "notices.write"),
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                });
        }
        if (operation.Parameters?.FirstOrDefault(p => p.Name == "text") is { } computed)
            operation.Parameters.Remove(computed);
        if (action.HttpMethod == "POST" && Api.CreatesResource("/" + action.RelativePath) &&
            operation.Responses?.Remove("200", out var success) == true)
            operation.Responses.Add("201", success);
        var binary = typeof(FileResult).IsAssignableFrom(context.MethodInfo.ReturnType) ||
            action.ActionDescriptor.EndpointMetadata.OfType<ProducesResponseTypeAttribute>()
                .Any(x => x.StatusCode == StatusCodes.Status200OK && typeof(FileResult).IsAssignableFrom(x.Type));
        if (binary &&
            operation.Responses?["200"] is OpenApiResponse fileResponse)
        {
            var media = action.ActionDescriptor.EndpointMetadata.OfType<ProducesAttribute>()
                .SelectMany(p => p.ContentTypes).DefaultIfEmpty("application/octet-stream").Distinct();
            fileResponse.Content = media.ToDictionary(type => type, _ => (IOpenApiMediaType)new OpenApiMediaType {
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" }
            });
        }
        foreach (var status in new[] { 400, 401, 403, 404, 405, 409, 415, 423, 429, 500 })
        {
            if (status == 423 && action.RelativePath is not ("api/v1/auth/login" or "api/v1/account/verify-password"
                or "api/v1/account/totp/enable" or "api/v1/account/totp/disable")) continue;
            operation.Responses?.TryAdd(status.ToString(), new OpenApiResponse
            {
                Description = Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status),
                Content = new Dictionary<string, IOpenApiMediaType>
                {
                    ["application/json"] = new OpenApiMediaType() {
                        Schema = context.SchemaGenerator.GenerateSchema(typeof(ErrorBody), context.SchemaRepository)
                    }
                }
            });
        }

        // 只对实际计入签发窗口或签名配额的端点声明限流响应头。
        if ((action.ActionDescriptor.EndpointMetadata.OfType<OpenScopeAttribute>().Any() ||
             action.RelativePath is "api/v1/auth/captcha" or "api/v1/auth/forgot" or "api/v1/auth/ldap" or
                 "api/v1/auth/login/verify-totp" or "api/v1/account/totp/setup" or "api/v1/account/totp/enable" or
                 "api/v1/account/totp/disable" or "api/v1/auth/oauth/{providerId}/authorize" or "api/v1/account/bindings/ldap" or "api/v1/account/email") &&
            operation.Responses?["429"] is OpenApiResponse limited)
        {
            static OpenApiHeader Count(string description) => new()
            {
                Description = description, Schema = new OpenApiSchema { Type = JsonSchemaType.Integer }
            };
            limited.Headers = new Dictionary<string, IOpenApiHeader>
            {
                ["Retry-After"] = Count("再次尝试前需要等待的秒数"),
                ["RateLimit-Limit"] = Count("触发限制的窗口配额"),
                ["RateLimit-Remaining"] = Count("当前剩余配额"),
                ["RateLimit-Reset"] = Count("距离配额恢复的秒数")
            };
        }
    }
}
