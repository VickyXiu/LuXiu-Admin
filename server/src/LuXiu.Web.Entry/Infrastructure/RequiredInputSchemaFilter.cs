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
        void Require(string name)
        {
            if (!properties.TryGetValue(name, out var definition)) return;
            (model.Required ??= new SortedSet<string>(StringComparer.Ordinal)).Add(name);
            if (definition is OpenApiSchema property) property.Type &= ~JsonSchemaType.Null;
        }

        foreach (var parameter in context.Type.GetConstructors().SelectMany(c => c.GetParameters()))
        {
            if (parameter.Name is null) continue;
            var name = JsonNamingPolicy.CamelCase.ConvertName(parameter.Name);
            if (parameter.IsDefined(typeof(RequiredAttribute), false)) Require(name);
            if (parameter.GetCustomAttributes(typeof(MaxLengthAttribute), false).FirstOrDefault() is MaxLengthAttribute { Length: > 0 } max &&
                parameter.ParameterType == typeof(string) && properties.TryGetValue(name, out var field) && field is OpenApiSchema text)
                text.MaxLength = max.Length;
        }

        // 直接返回 ALTCHA 库的挑战对象，声明当前签发器保证提供的字段，避免再复制一份协议模型。
        if (context.Type == typeof(Altcha.Challenge))
        {
            model.Description = "一次性签名挑战。将整个对象交给 ALTCHA v2 组件，保留参数的原始类型。";
            Require("signature");
            Require("parameters");
        }
        if (context.Type == typeof(Altcha.ChallengeParameters))
        {
            model.Description = "ALTCHA v2 工作量证明参数。expiresAt 使用 Unix 时间戳（秒）。";
            foreach (var name in new[] { "algorithm", "nonce", "salt", "cost", "keyLength", "keyPrefix", "keySignature", "expiresAt" })
                Require(name);
        }
    }
}
