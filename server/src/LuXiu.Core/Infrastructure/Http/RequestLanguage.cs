using Microsoft.AspNetCore.Mvc.ModelBinding;

/// <summary>请求语言选择与校验错误转换。</summary>
public static class RequestLanguage
{
    /// <summary>判断是否属于英语语言系列，包括区域变体。</summary>
    public static bool IsEnglish(string language) => language.Equals("en", StringComparison.OrdinalIgnoreCase) ||
        language.StartsWith("en-", StringComparison.OrdinalIgnoreCase);

    /// <summary>按首选顺序匹配启用语种，精确匹配优先于同系列回退。</summary>
    internal static string Select(IEnumerable<string> preferences, IEnumerable<string> active, string? defaultLanguage,
        IReadOnlyCollection<string> excluded)
    {
        var options = active.Where(code => !excluded.Any(tag =>
            tag.Equals(code, StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith(tag + "-", StringComparison.OrdinalIgnoreCase) &&
            !preferences.Contains(code, StringComparer.OrdinalIgnoreCase))).ToArray();
        var fallback = options.FirstOrDefault(code => code.Equals(defaultLanguage, StringComparison.OrdinalIgnoreCase))
            ?? options.FirstOrDefault() ?? defaultLanguage ?? active.First();
        foreach (var tag in preferences)
        {
            if (tag == "*") break;
            var match = options.FirstOrDefault(code => code.Equals(tag, StringComparison.OrdinalIgnoreCase))
                ?? options.FirstOrDefault(code => code.Split('-')[0].Equals(tag.Split('-')[0], StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return fallback;
    }

    /// <summary>解析请求的首选语种。</summary>
    public static string Resolve(HttpRequest request)
    {
        var ctx = request.HttpContext;
        if (ctx.Items[typeof(RequestLanguage)] is string language) return language;
        var tags = request.GetTypedHeaders().AcceptLanguage;
        var excluded = tags.Where(x => x.Quality == 0).Select(x => x.Value.ToString()).ToArray();
        var values = tags.Where(x => x.Quality is null or > 0)
            .OrderByDescending(x => x.Quality ?? 1).Select(x => x.Value.ToString()).ToArray();
        try
        {
            var translations = ctx.RequestServices.GetRequiredService<Translations>();
            var tenant = ctx.RequestServices.GetService<Access>()?.Tenant;
            if (tenant == null && ctx.RequestServices.GetService<Database>() is { } database && database.Context.TenantId != 0)
                tenant = database.Main.Get<Tenant>(database.Context.Owner);
            if (tenant?.LanguageCodes is { Length: > 0 })
            {
                var allowed = ctx.RequestServices.GetRequiredService<LanguageService>().Available(tenant);
                language = Select(values, allowed.Select(l => l.Code), allowed.FirstOrDefault(l => l.IsDefault)?.Code, excluded);
            }
            else language = translations.Resolve(values, excluded);
        }
        catch (Exception)
        {
            // Errors must remain renderable during a database or cache outage.
            language = Select(values, ["zh-CN", "en-US"],
                LanguageSeed.DefaultCode(ctx.RequestServices.GetService<IConfiguration>()), excluded);
        }
        ctx.Items[typeof(RequestLanguage)] = language;
        ctx.Response.Headers.AppendCommaSeparatedValues("Vary", "Accept-Language");
        ctx.Response.Headers.ContentLanguage = language;
        return language;
    }

    /// <summary>将模型校验结果转换为语义错误。</summary>
    public static Fault Validation(ActionContext context)
    {
        // Return only public parameter/property names, never binding errors, attempted values or JSON fragments.
        var names = context.ActionDescriptor.Parameters
            .SelectMany(p => p.ParameterType.IsClass && p.ParameterType != typeof(string)
                ? p.ParameterType.GetProperties().Select(prop => prop.Name)
                : new[] { p.Name })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keys = context.ModelState.Where(x => x.Value?.ValidationState == ModelValidationState.Invalid)
            .Select(x => x.Key).ToArray();
        var fields = keys.Select(k => k.TrimStart('$', '.').Split('.', '[')[0])
            .Where(names.Contains).Select(JsonNamingPolicy.CamelCase.ConvertName)
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        if (fields.Length == 0 && keys.Any(k => k is "" or "$" || k.StartsWith("$.")))
            return new Fault(ErrorCodes.RequestBodyInvalid);
        return new Fault(ErrorCodes.ModelValidationFailed, ("fields", fields));
    }
}
