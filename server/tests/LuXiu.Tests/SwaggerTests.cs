using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task ScalarUsesTheLocalSwaggerDocumentAndBundle()
    {
        using var response = await api.GetAsync("/scalar");
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"url\":\"swagger/v1/swagger.json\"", html);
        Assert.Contains("\"telemetry\":false", html);
        Assert.DoesNotContain("https://cdn.", html);
        foreach (var file in new[] { "scalar.js", "scalar.aspnetcore.js" })
        {
            Assert.Contains($"src=\"{file}\"", html);
            var bundle = new Uri(response.RequestMessage!.RequestUri!, file);
            Assert.Equal(api.BaseAddress!.Authority, bundle.Authority);
            using var asset = await api.GetAsync(bundle);
            asset.EnsureSuccessStatusCode();
            Assert.Contains("javascript", asset.Content.Headers.ContentType!.MediaType);
        }
        Assert.Contains("Swagger UI", await api.GetStringAsync("/swagger"));
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        Assert.Equal("3.0.4", document["openapi"]!.ToString());
        Assert.Equal(370, document["paths"]!.AsObject().Count);
        Assert.Equal(482, document["paths"]!.AsObject().Sum(p => p.Value!.AsObject().Count));
    }

    [Fact]
    public async Task SwaggerDocumentsMaskedOnlineIpAndAuditedDisclosure()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var address = document["components"]!["schemas"]!["OnlineUser"]!["properties"]!["ip"]!;
        Assert.Equal("string", address["type"]!.ToString());
        Assert.True(address["nullable"]!.GetValue<bool>());
        Assert.True(address["readOnly"]!.GetValue<bool>());
        Assert.Equal("脱敏后的登录 IP。", address["description"]!.ToString());

        var paths = document["paths"]!;
        var operation = paths["/api/v1/ops/online-users/{sid}/reveal-ip"]!["post"]!;
        Assert.Contains("audit.ip", operation["description"]!.ToString());
        Assert.Null(operation["requestBody"]);
        var sid = Assert.Single(operation["parameters"]!.AsArray())!;
        Assert.Equal("sid", sid["name"]!.ToString());
        Assert.Equal("path", sid["in"]!.ToString());
        Assert.True(sid["required"]!.GetValue<bool>());
        var responses = operation["responses"]!;
        Assert.Null(responses["201"]);
        foreach (var status in new[] { "401", "403", "404" }) Assert.NotNull(responses[status]);
        Assert.Equal("#/components/schemas/AuditAddressResult",
            responses["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
    }

    [Fact]
    public async Task SwaggerDocumentsOfflineChallengeAndRateLimitHeaders()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var schemas = document["components"]!["schemas"]!;
        var routes = document["paths"]!;
        const string path = "/api/v1/auth/captcha";
        Assert.Null(schemas["CaptchaPoint"]);
        Assert.Contains("ALTCHA", routes[path]!["get"]!["summary"]!.ToString());
        var verify = routes[path + "/verify"]!["post"]!;
        Assert.Equal("#/components/schemas/CaptchaVerification",
            verify["requestBody"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        Assert.Equal("#/components/schemas/CaptchaPassResult",
            verify["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        Assert.Equal(new[] { "captchaId", "payload" }, schemas["CaptchaVerification"]!["required"]!.AsArray().Select(p => p!.ToString()));
        var body = schemas["CaptchaVerification"]!["properties"]!;
        Assert.Equal(2, body.AsObject().Count);
        Assert.Equal(16384, body["payload"]!["maxLength"]!.GetValue<int>());
        var image = schemas["CaptchaImage"]!["properties"]!;
        Assert.Equal(new[] { "captchaId", "challenge", "expiresIn", "imageBase64", "mode" }, image.AsObject().Select(p => p.Key).Order());
        Assert.Equal("#/components/schemas/Challenge", image["challenge"]!["$ref"]!.ToString());
        Assert.Equal(new[] { "parameters", "signature" }, schemas["Challenge"]!["required"]!.AsArray().Select(p => p!.ToString()));
        Assert.Equal(new[] { "algorithm", "cost", "expiresAt", "keyLength", "keyPrefix", "keySignature", "nonce", "salt" },
            schemas["ChallengeParameters"]!["required"]!.AsArray().Select(p => p!.ToString()));
        foreach (var (route, method) in new[] { (path, "get"), ("/api/v1/auth/forgot", "post"),
            ("/api/v1/auth/oauth/{providerId}/authorize", "post"), ("/api/v1/open/overview", "get") })
        {
            var headers = routes[route]![method]!["responses"]!["429"]!["headers"]!;
            foreach (var name in new[] { "Retry-After", "RateLimit-Limit", "RateLimit-Remaining", "RateLimit-Reset" })
                Assert.Equal("integer", headers[name]!["schema"]!["type"]!.ToString());
        }
    }

    [Fact]
    public async Task SwaggerDocumentsOptionalArchiveTimeAndTranslationTargets()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var schemas = document["components"]!["schemas"]!;
        var archive = schemas["ArchiveInput"]!;
        Assert.DoesNotContain(archive["required"]!.AsArray(), p => p!.ToString() == "runAt");
        Assert.True(archive["properties"]!["runAt"]!["nullable"]!.GetValue<bool>());
        var operation = document["paths"]!["/api/v1/lang-texts/menu-options"]!["get"]!;
        Assert.Contains("languages.manage", operation["description"]!.ToString());
        Assert.DoesNotContain("menus.manage", operation["description"]!.ToString());
        Assert.Equal("#/components/schemas/TranslationMenuOptionArrayResult",
            operation["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        Assert.Equal("#/components/schemas/TranslationMenuOption",
            schemas["TranslationMenuOptionArrayResult"]!["properties"]!["data"]!["items"]!["$ref"]!.ToString());
        var fields = schemas["TranslationMenuOption"]!["properties"]!;
        Assert.Equal(new[] { "id", "parentId", "sortNo", "title" },
            schemas["TranslationMenuOption"]!["required"]!.AsArray().Select(n => n!.ToString()).Order());
        foreach (var name in new[] { "id", "parentId", "title" }) Assert.Equal("string", fields[name]!["type"]!.ToString());
        Assert.NotEqual(true, fields["title"]!["nullable"]?.GetValue<bool>());
        Assert.Equal("integer", fields["sortNo"]!["type"]!.ToString());
        var label = schemas["LangText"]!["properties"]!["targetLabel"]!;
        Assert.Equal("string", label["type"]!.ToString());
        Assert.True(label["nullable"]!.GetValue<bool>());
        Assert.True(label["readOnly"]!.GetValue<bool>());
        var keys = schemas["LanguageBundle"]!["properties"]!["overriddenKeys"]!;
        Assert.Contains(schemas["LanguageBundle"]!["required"]!.AsArray(), n => n!.ToString() == "overriddenKeys");
        Assert.NotEqual(true, keys["nullable"]?.GetValue<bool>());
        Assert.Equal("array", keys["type"]!.ToString());
        Assert.Equal("string", keys["items"]!["type"]!.ToString());
        Assert.Contains("数据库类型编号", schemas["Tenant"]!["properties"]!["dbType"]!["description"]!.ToString());
    }

    [Fact]
    public async Task SwaggerDocumentsAutomaticRoutingTotpAndPrivateAccountSetup()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var paths = document["paths"]!;
        var schemas = document["components"]!["schemas"]!;
        Assert.Null(paths["/api/v1/auth/tenants"]);
        Assert.Null(schemas["Branding"]!["properties"]!["tenants"]);
        Assert.Null(schemas["Branding"]!["properties"]!["allowTenantSelect"]);
        foreach (var input in new[] { "LoginRequest", "ForgotRequest" })
            Assert.True(schemas[input]!["properties"]!["tenantId"]!["nullable"]!.GetValue<bool>());
        foreach (var route in new[] { "auth/login", "auth/login/select-tenant", "auth/login/verify-totp", "auth/ldap" })
        {
            var op = paths["/api/v1/" + route]!["post"]!;
            Assert.Empty(op["security"]!.AsArray());
            Assert.Equal("#/components/schemas/SignInResultResult",
                op["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        }
        foreach (var (suffix, model) in new[] { ("", "TotpStatus"), ("/setup", "TotpSetup"),
                     ("/enable", "TotpStatus"), ("/disable", "TotpStatus") })
        {
            var op = paths["/api/v1/account/totp" + suffix]![suffix == "" ? "get" : "post"]!;
            Assert.Null(op["security"]); // 继承全局 Bearer 认证。
            Assert.Equal($"#/components/schemas/{model}Result",
                op["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
            Assert.NotNull(op["responses"]!["401"]);
            if (suffix != "") Assert.NotNull(op["responses"]!["429"]!["headers"]!["Retry-After"]);
        }
        string[] Fields(string name) => schemas[name]!["properties"]!.AsObject().Select(p => p.Key).Order().ToArray();
        Assert.Equal(new[] { "code", "name", "tenantId" }, Fields("SignInChoice"));
        Assert.Equal(new[] { "accountName", "issuer", "otpauthUri", "secret" }, Fields("TotpSetup"));
        Assert.Equal(new[] { "enabled" }, Fields("TotpStatus"));
        Assert.Equal(new[] { "code", "currentPassword" }, Fields("TotpChange"));
        Assert.Equal(new[] { "code", "twoFactorToken" }, Fields("VerifyTotpRequest"));
        Assert.Equal(new[] { "selectionToken", "tenantId" }, Fields("SelectTenantRequest"));
        foreach (var key in new[] { "requiresTenantSelection", "selectionToken", "tenantChoices", "requiresTwoFactor", "twoFactorToken" })
            Assert.Contains(key, Fields("SignInResult"));
        foreach (var model in new[] { "User", "MeInfo" })
        {
            Assert.DoesNotContain("encryptedTotpSecret", Fields(model));
            Assert.DoesNotContain("totpLastStep", Fields(model));
        }
        Assert.Null(schemas["AccountDirectory"]);
    }

    [Fact]
    public async Task SwaggerDocumentsSystemIdentitySignedRoutesAndTenantResets()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        Assert.Equal("3.0.4", document["openapi"]!.ToString());
        var paths = document["paths"]!.AsObject();
        var schemas = document["components"]!["schemas"]!;
        Assert.Null(paths["/api/v1/auth/tenants"]);
        Assert.NotNull(paths["/api/v1/operations/schema/tables"]!["get"]);
        Assert.DoesNotContain(paths, p => p.Key.StartsWith("/api/v1/open/platform/", StringComparison.Ordinal));
        var system = LuXiu.Core.OpenCatalogSeed.All.Where(e => e.Realm == "SYSTEM").ToList();
        Assert.Equal(11, system.Count);
        foreach (var endpoint in system)
        {
            Assert.Matches(@"^system\.(tenant|log)\.", endpoint.Code);
            Assert.Matches(@"^/api/v1/open/(overview|tenants(?:/.*)?|system/logs/(login|operations))$", endpoint.Path);
            Assert.Contains(endpoint.Code, paths[endpoint.Path]![endpoint.Method.ToLowerInvariant()]!["description"]!.ToString());
        }
        foreach (var path in new[] { "dict-items/{id}", "parameters/{id}", "languages/{id}", "languages/{code}/bundle",
            "regions", "notification-rules/{businessType}", "notification-templates/{id}", "report-datasets/{id}", "open-api/settings/{code}",
            "open-api/defaults", "audit/archive-settings", "ops/tasks/{id}" })
            Assert.NotNull(paths["/api/v1/" + path + "/reset"]!["post"]!["responses"]!["200"]);
        const string rules = "/api/v1/notification-rules/{businessType}";
        var reset = paths[rules + "/reset"]!["post"]!;
        Assert.Contains("settings.manage", reset["description"]!.ToString());
        Assert.Contains("恢复全局通知规则", reset["summary"]!.ToString());
        foreach (var action in new[] { reset, paths[rules]!["put"]! })
            Assert.Equal("#/components/schemas/NotificationRuleViewResult",
                action["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.ToString());
        var properties = schemas["NotificationRuleView"]!["properties"]!;
        Assert.Null(properties["encryptedWebhook"]);
        Assert.True(properties["webhookUrl"]!["nullable"]!.GetValue<bool>());
        Assert.Contains("掩码", properties["webhookUrl"]!["description"]!.ToString());
        Assert.Contains("恢复", properties["canReset"]!["description"]!.ToString());
        foreach (var field in properties.AsObject())
        {
            Assert.False(string.IsNullOrWhiteSpace(field.Value!["description"]?.ToString()), field.Key);
            if (field.Key != "webhookUrl") Assert.NotEqual(true, field.Value["nullable"]?.GetValue<bool>());
        }
        var me = schemas["MeInfo"]!["properties"]!;
        Assert.Equal("boolean", me["isSuperAdmin"]!["type"]!.ToString());
        Assert.Equal("string", me["tenantId"]!["type"]!.ToString());
        Assert.NotNull(me["actingTenant"]);
        Assert.NotNull(schemas["LoginRequest"]!["properties"]!["tenantCode"]);
        foreach (var model in new[] { "MeInfo", "Tenant", "Space", "TenantChoice" })
        {
            Assert.Null(schemas[model]!["properties"]!["isPlatform"]);
            Assert.Null(schemas[model]!["properties"]!["platform"]);
        }
        foreach (var model in new[] { "Menu", "MenuInput" })
        {
            var fields = schemas[model]!["properties"]!;
            Assert.Equal("boolean", fields["superAdminOnly"]!["type"]!.ToString());
            foreach (var field in new[] { "scope", "tenantId", "revoked" }) Assert.Null(fields[field]);
        }
        foreach (var model in new[] { "Parameter", "DictItem", "Language", "LanguageBundle", "LangText", "ReportDataset",
            "NotificationRuleView", "NotificationTemplateView", "EndpointPolicy", "OpenDefaults", "LogArchiveSetting", "ScheduledTask" })
        foreach (var property in new[] { "isOverridden", "canReset" })
            Assert.Equal("boolean", schemas[model]!["properties"]![property]!["type"]!.ToString());
    }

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
