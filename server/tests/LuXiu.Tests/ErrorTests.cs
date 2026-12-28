using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LuXiu.Core;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData("zh-CN", "字典项归属仅允许系统公共或企业私有，且须与当前空间匹配。")]
    [InlineData("en-US", "Dictionary ownership must be System shared or Enterprise private and match the current workspace.")]
    public async Task DictionaryOwnerMessageMatchesThePublishedTranslation(string language, string expected)
    {
        Language(language);
        await Login();
        var type = (await Call("dict-types?keyword=org_type"))["items"]![0]!;
        var error = await Call("dict-items", new { dictTypeId = Id(type), ownerScope = "TENANT", label = "Scope",
            value = "INVALID_SCOPE", orderNo = 0, status = 1, isDefault = false }, 400);
        Assert.Equal(ErrorCodes.DictOwnerInvalid, error["code"]!.ToString());
        Assert.Equal(expected, error["message"]!.ToString());
        var bundle = await Call($"languages/{language}/bundle");
        Assert.Equal(expected, bundle["texts"]!["error." + ErrorCodes.DictOwnerInvalid]!.ToString());
    }

    private void Language(string? language)
    {
        api.DefaultRequestHeaders.AcceptLanguage.Clear();
        if (language != null) api.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
    }

    [Theory]
    [InlineData("zh-CN", "租户绑定域名无效。")]
    [InlineData("en-US", "The tenant host is invalid.")]
    [InlineData("de-DE, en-GB;q=0.8, zh-CN;q=0.5", "The tenant host is invalid.")]
    [InlineData("en;q=0, fr", "租户绑定域名无效。")]
    [InlineData(null, "租户绑定域名无效。")]
    public async Task HostErrorIsLocalized(string? language, string expected)
    {
        await Login();
        Language(language);
        var error = await Call("tenants", new { tenantType = 1, status = 1, grantedMenuIds = new[]{"123"}, adminRealName = "Owner", name = "租户", code = "invalidhost", host = "invalid host" }, 400);
        Assert.Equal("TENANT_HOST_INVALID", error["code"]!.ToString());
        Assert.Equal(expected, error["message"]!.ToString());
        Assert.NotEmpty(error["traceId"]!.ToString());
        Assert.Empty(error["details"]!.AsObject());
    }

    [Fact]
    public async Task TemplateParametersAreStableAndSafe()
    {
        await Login();
        foreach (var lang in new[] { "zh-CN", "en-US" })
        {
            Language(lang);
            var error = await Call("tenants", new { tenantType = 1, status = 1, grantedMenuIds = new[]{"123"}, adminRealName = "Owner", code = "length", name = new string('x', 101) }, 400);
            Assert.Equal("FIELD_TOO_LONG", error["code"]!.ToString());
            Assert.Equal("name", error["details"]!["field"]!.ToString());
            Assert.Equal(100, error["details"]!["max"]!.GetValue<int>());
            Assert.Contains("100", error["message"]!.ToString());
            Assert.DoesNotContain("{", error["message"]!.ToString());
            var passwordError = await Call("tenants", new { name = "New", code = "pwd", tenantType = 1, status = 1, adminRealName = "Owner", grantedMenuIds = new[]{ "123" }, adminAccount = "admin",
                adminPassword = "abc123" }, 400);
            Assert.Equal("PASSWORD_LENGTH_INVALID", passwordError["code"]!.ToString());
            Assert.Equal(8, passwordError["details"]!["min"]!.GetValue<int>());
            Assert.Equal(128, passwordError["details"]!["max"]!.GetValue<int>());
            Assert.DoesNotContain("abc123", passwordError.ToString());
        }
    }

    [Fact]
    public async Task BindingErrorsExposeOnlyPublicFieldNames()
    {
        await Login();
        foreach (var lang in new[] { "zh-CN", "en-US" })
        {
            Language(lang);
            var error = await Call("tenants", new { tenantType = 1, grantedMenuIds = new[]{"123"}, adminRealName = "Owner", name = "Name", code = "ab", status = "private-input" }, 400);
            Assert.Equal("MODEL_VALIDATION_FAILED", error["code"]!.ToString());
            Assert.Equal("status", error["details"]!["fields"]![0]!.ToString());
            Assert.DoesNotContain("private-input", error.ToString());
            Assert.Equal(lang == "zh-CN" ? "请检查请求字段的类型和必填项。" : "Check the required fields and their data types.",
                error["message"]!.ToString());
            var missing = await Call("tenants", new { code = "ab" }, 400);
            Assert.Contains(missing["details"]!["fields"]!.AsArray(), f => f!.ToString() == "name");
            var date = await Call("tenants", new { tenantType = 1, status = 1, grantedMenuIds = new[]{"123"}, adminRealName = "Owner", code = "abc", name = "Example", expireTime = 7 }, 400);
            Assert.Equal("expireTime", date["details"]!["fields"]![0]!.ToString());
            var query = await Call("tenants?pageSize=wrong", status: 400);
            Assert.Equal("pageSize", query["details"]!["fields"]![0]!.ToString());
        }
    }

    [Fact]
    public async Task InvalidJsonAndUnknownRouteUseTheEnvelope()
    {
        Language("en");
        using var result = await api.PostAsync("auth/login", new StringContent("{", Encoding.UTF8, "application/json"));
        var error = JsonNode.Parse(await result.Content.ReadAsStringAsync())!;
        Assert.Equal("REQUEST_BODY_INVALID", error["code"]!.ToString());
        Assert.Contains("en-US", result.Content.Headers.ContentLanguage);
        Assert.Contains("Accept-Language", result.Headers.Vary);
        using var unsupported = await api.PostAsync("auth/login", new StringContent("body", Encoding.UTF8, "text/plain"));
        Assert.Equal(415, (int)unsupported.StatusCode);
        var mediaError = JsonNode.Parse(await unsupported.Content.ReadAsStringAsync())!;
        Assert.Equal("UNSUPPORTED_MEDIA_TYPE", mediaError["code"]!.ToString());
        Assert.Equal("ENDPOINT_NOT_FOUND", (await Call("missing", status: 404))["code"]!.ToString());
        Assert.Equal("METHOD_NOT_ALLOWED", (await Call("auth/login", status: 405))["code"]!.ToString());
    }

    [Fact]
    public async Task TenantConnectionAndProtectedResourcesHaveDistinctCodes()
    {
        await Login();
        Language("en-US");
        var tenant = await CreateTenant(2);
        var code = tenant["code"]!.ToString();
        var path = "tenants/" + Id(tenant);
        var change = await Call(path, new { status = 1, name = "east", code, tenantType = 1 }, 400, "PUT");
        Assert.Equal("TENANT_ISOLATION_CHANGE_NOT_ALLOWED", change["code"]!.ToString());
        var config = await Call(path, new { status = 1, name = "east", code, tenantType = 2, dbType = host.UseMySql ? 0 : 2, configId = "new" }, 400, "PUT");
        Assert.Equal("TENANT_CONFIG_ID_IMMUTABLE", config["code"]!.ToString());
        var bad = await Call(path, new { status = 1, name = "east", code, tenantType = 2, configId = code,
            dbType = host.UseMySql ? 0 : 2, slaveConnections = "private-connection" }, 400, "PUT");
        Assert.Equal("TENANT_SLAVE_CONNECTIONS_INVALID", bad["code"]!.ToString());
        Assert.DoesNotContain("private-connection", bad.ToString());
        var type = Id((await Call("dict-types?keyword=org_type"))["items"]![0]!);
        Assert.Equal("DICT_TYPE_PROTECTED",
            (await Call("dict-types/" + type, status: 409, method: "DELETE"))["code"]!.ToString());
    }

    [Fact]
    public async Task AuthorizationAndHierarchyErrorsKeepTheirMeaningAcrossLocales()
    {
        Language("en-US");
        var rejected = await Call("tenants", status: 401);
        Assert.Equal("UNAUTHORIZED", rejected["code"]!.ToString());
        Assert.Equal("Please sign in again.", rejected["message"]!.ToString());
        await Login();
        var tenant = await CreateTenant();
        await Switch(Id(tenant));
        var id = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, name = "North", code = "north" }, 201));
        foreach (var lang in new[] { "en-US", "zh-CN" })
        {
            Language(lang);
            var cycle = await Call("orgs/" + id, new { orgType = "301", status = 1, sortNo = 0, name = "North", code = "north", parentId = id }, 400, "PUT");
            Assert.Equal("ORG_PARENT_CYCLE", cycle["code"]!.ToString());
            var grant = await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "example", name = "Example",
                permissionCodes = new[] { "platform.tenants.manage" } }, 403);
            Assert.Equal("ROLE_GRANT_FORBIDDEN", grant["code"]!.ToString());
            foreach (var error in new[] { cycle, grant })
                Assert.Equal(lang == "zh-CN", Regex.IsMatch(error["message"]!.ToString(), @"[\u4e00-\u9fff]"));
        }
    }

    [Fact]
    public void EveryCodeHasMatchingLocalizedTemplates()
    {
        var codes = typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetRawConstantValue()!).Order().ToArray();
        Assert.Equal(codes, ErrorCatalog.All.Keys.Order().ToArray());
        var localizer = new BuiltInErrorMessageLocalizer();
        static string[] Parameters(string template) =>
            Regex.Matches(template, @"\{(\w+)\}").Select(m => m.Groups[1].Value).Order().ToArray();
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        var texts = JsonNode.Parse(stream)!;
        foreach (var (code, definition) in ErrorCatalog.All)
        {
            Assert.Matches("^[A-Z][A-Z0-9_]+$", code);
            Assert.InRange(definition.Status, 400, 599);
            Assert.Equal(definition.Chinese, texts["zh-CN"]!["error." + code]!.ToString());
            Assert.Equal(definition.English, texts["en-US"]!["error." + code]!.ToString());
            Assert.Matches(@"[\u4e00-\u9fff]", definition.Chinese);
            Assert.NotEmpty(definition.English);
            Assert.DoesNotMatch(@"[\u4e00-\u9fff]", definition.English);
            Assert.Equal(Parameters(definition.Chinese), Parameters(definition.English));
            var values = Parameters(definition.English).ToDictionary(key => key, _ => (object)1);
            foreach (var lang in new[] { "en-US", "zh-CN" })
                Assert.DoesNotContain("{", localizer.Localize(code, lang, values));
        }
        if (Environment.GetEnvironmentVariable("LUXIU_ERROR_CATALOG_OUTPUT") is { Length: > 0 } file)
        {
            var catalog = codes.ToDictionary(code => "error." + code, code => new Dictionary<string, object>
            {
                ["status"] = ErrorCatalog.All[code].Status,
                ["zh-CN"] = ErrorCatalog.All[code].Chinese,
                ["en-US"] = ErrorCatalog.All[code].English,
                ["parameters"] = Parameters(ErrorCatalog.All[code].English)
            });
            File.WriteAllText(file, JsonSerializer.Serialize(catalog, new JsonSerializerOptions
            {
                WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
        }
    }
}
