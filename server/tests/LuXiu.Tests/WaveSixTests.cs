using LuXiu.Core;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task EndpointPoliciesRespectTheCurrentTenantRealm(int kind)
    {
        const string platformCode = "platform.tenant.list";
        const string path = "open-api/settings";
        static string[] Codes(JsonArray rows) => rows.Select(row => row!["code"]!.ToString()).Order().ToArray();
        await Login();
        var all = (await Call(path)).AsArray();
        Assert.Equal(Codes((await Call("open-api/endpoints?allRealms=true")).AsArray()), Codes(all));
        Assert.Contains(platformCode, Codes(all));

        var tenant = await NewOwner(kind);
        // 模拟库中已有跨域策略，读写校验不能依赖开户时的过滤。
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(Id(tenant))));
        Assert.False(store.Rows<EndpointPolicy>().Any(row => row.Code == platformCode));
        store.Add(new EndpointPolicy { Code = platformCode, RecordMode = "SUMMARY" });

        var directory = (await Call("open-api/endpoints")).AsArray();
        var policies = (await Call(path)).AsArray();
        Assert.Equal(Codes(directory), Codes(policies));
        Assert.All(directory, entry => Assert.Equal("TENANT", entry!["realm"]!.ToString()));
        await Call("open-api/endpoints?allRealms=true", status: 403);
        var policy = policies.Single(p => p!["code"]!.ToString() == "orgs.read")!;
        policy["maintenance"] = true;
        await Call(path + "/" + platformCode, policy, 403, "PUT");
        Assert.True((await Call(path + "/orgs.read", policy, method: "PUT"))["maintenance"]!.GetValue<bool>());
        await Login();
        await Switch(Id(tenant));
        Assert.Equal(Codes(directory), Codes((await Call(path)).AsArray()));
        await Call(path + "/" + platformCode, policy, 403, "PUT");
    }

    [Fact]
    public async Task OpenDirectoryUsesOrganizationAndAccountLabels()
    {
        await NewOwner();
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            Language(language);
            var endpoints = (await Call("open-api/endpoints")).AsArray();
            string Description(string code) => endpoints.Single(x => x!["code"]!.ToString() == code)!["description"]!.ToString();
            Assert.Equal(language == "zh-CN" ? "组织列表" : "List organizations", Description("orgs.read"));
            Assert.Equal(language == "zh-CN" ? "账号列表" : "List accounts", Description("users.read"));
        }
    }

    private async Task<(int Status, string Code, JsonNode? Data)> InvokeOpen(JsonNode app, string code,
        object? input = null, string? token = null, string? id = null, JsonNode? parallel = null, string query = "")
    {
        var action = OpenCatalog.All.Single(x => x.Code == code);
        var path = Regex.Replace(action.Path, @"\{[a-zA-Z]+\}", id ?? "999999") + query;
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var nonce = Guid.NewGuid().ToString("N");
        using var req = new HttpRequestMessage(new HttpMethod(action.Method), path);
        if (action.Payload == "UPLOAD")
        {
            var multipart = new MultipartFormDataContent();
            multipart.Add(new StringContent("Document"), "file", "document.txt");
            req.Content = multipart;
        }
        else if (input is HttpContent content) req.Content = content;
        else if (input != null || action.Method is not ("GET" or "DELETE"))
            req.Content = new StringContent(JsonSerializer.Serialize(input ?? new { }), Encoding.UTF8, "application/json");
        var digest = Convert.ToHexStringLower(SHA256.HashData(req.Content == null ? [] : await req.Content.ReadAsByteArrayAsync()));
        var canonical = $"{action.Method}\n{path}\n{time}\n{nonce}\n{digest}";
        var bytes = Encoding.UTF8.GetBytes((parallel ?? app)["appSecret"]!.ToString());
        req.Headers.Add("X-App-Key", app["appKey"]!.ToString());
        req.Headers.Add("X-Nonce", nonce);
        req.Headers.Add("X-Timestamp", time);
        req.Headers.Add("X-Signature", Convert.ToHexStringLower(HMACSHA256.HashData(bytes, Encoding.UTF8.GetBytes(canonical))));
        if (parallel != null) req.Headers.Add("X-Key-Id", Id(parallel["key"]!));
        if (token != "") req.Headers.Add("Idempotency-Key", token ?? Guid.NewGuid().ToString("N"));
        using var client = host.CreateClient();
        using var response = await client.SendAsync(req);
        var result = response.Content.Headers.ContentType?.MediaType == "application/json"
            ? JsonNode.Parse(await response.Content.ReadAsStringAsync()) : null;
        return ((int)response.StatusCode, result?["code"]?.ToString() ?? "", result?["data"]);
    }

    [Fact]
    public async Task WaveSixSignedNoticeListFiltersByStringStatus()
    {
        const string scope = "tenant.notice.manage.list";
        using var services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<Database>().Main;
        var policy = store.Rows<EndpointPolicy>().First(x => x.Code == scope);
        try
        {
            store.Db.Updateable<EndpointPolicy>().SetColumns(x => x.Enabled == true)
                .Where(x => x.Code == scope).ExecuteCommand();
            await NewOwner();
            var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Release", content = "Published bulletin" }, 201);
            await Call("notices/" + Id(draft) + "/publish", Revision(draft));
            await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Planning", content = "Unpublished bulletin" }, 201);
            var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Reader", allowedScopes = new[] { scope } }, 201);
            var result = await InvokeOpen(app, scope, query: "?status=PUBLISHED");
            Assert.True(result.Status == 200, $"{result.Status} {result.Code}");
            Assert.Equal(1, Number(result.Data!, "total"));
            Assert.Equal(Id(draft), Id(Assert.Single(result.Data!["items"]!.AsArray())!));

            var swagger = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
            var parameters = swagger["paths"]!["/api/v1/open/notices"]!["get"]!["parameters"]!.AsArray();
            var status = Assert.Single(parameters, p => p!["in"]!.ToString() == "query" &&
                p["name"]!.ToString().Equals("status", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("string", status!["schema"]!["type"]!.ToString());
        }
        finally { store.Db.Updateable(policy).ExecuteCommand(); }
    }

    [Fact]
    public void WaveSixCatalogMatchesEachHttpHandlerExactly()
    {
        var descriptors = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items;
        var actions = descriptors.OfType<ControllerActionDescriptor>().Where(a =>
            a.AttributeRouteInfo?.Template?.StartsWith("api/v1/open/", StringComparison.Ordinal) == true ||
            a.EndpointMetadata.OfType<OpenScopeAttribute>().Any()).Select(a =>
        {
            var code = Assert.Single(a.EndpointMetadata.OfType<OpenScopeAttribute>()).Code;
            var method = Assert.Single(Assert.Single(a.MethodInfo.GetCustomAttributes(typeof(HttpMethodAttribute), true)
                .Cast<HttpMethodAttribute>()).HttpMethods);
            return (code, method, "/" + a.AttributeRouteInfo!.Template!.Replace(":long", ""));
        }).ToArray();
        Assert.Equal(72, actions.Length);
        Assert.Equal(72, actions.Select(x => x.code).Distinct().Count());
        Assert.Equal(72, actions.Select(x => (x.method, x.Item3)).Distinct().Count());
        Assert.Equal(OpenCatalog.All.Select(e => (e.Code, e.Method, e.Path)).Order(), actions.Order());
    }

    [Fact]
    public async Task WaveSixSignedRoutesEnforceEveryScopeAndRunInTheirOwnRealm()
    {
        using var services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<Database>().Main;
        var initial = store.Rows<EndpointPolicy>().ToList();
        Assert.Equal(OpenCatalog.All.Count, initial.Count);
        var errors = new List<string>();
        try
        {
            store.Db.Updateable<EndpointPolicy>().SetColumns(x => x.Enabled == true).Where(x => x.Id > 0).ExecuteCommand();
            await Login();
            foreach (var realm in new[] { "PLATFORM", "TENANT" })
            {
                if (realm == "TENANT") await NewOwner(2);
                var scopes = OpenCatalog.All.Where(e => e.Realm == realm).ToList();
                var allowedScopes = scopes.Select(e => e.Code).ToArray();
                var dir = (await Call("open-api/endpoints")).AsArray();
                Assert.Equal(allowedScopes.Order(), dir.Select(x => x!["code"]!.ToString()).Order());
                var app = await Call("open-api/apps", new { status = 1, name = "Integration", allowedScopes, rateLimitPerMin = 500 }, 201);
                var other = await Call("open-api/apps", new { status = 1, name = "No scopes", allowedScopes = Array.Empty<string>(), rateLimitPerMin = 500 }, 201);
                foreach (var endpoint in scopes)
                {
                    var denied = await InvokeOpen(other, endpoint.Code);
                    if (denied.Status != 403 || denied.Code != ErrorCodes.OpenScope)
                        errors.Add($"{endpoint.Code} ungranted {denied.Status} {denied.Code}");
                    var result = await InvokeOpen(app, endpoint.Code);
                    if (endpoint.Code == "tenant.dictionary.delete" && result is (403, "FORBIDDEN", _)) continue;
                    if (result.Status is not (200 or 201 or 400 or 404 or 409 or 415) ||
                        (endpoint.Method == "GET" && !endpoint.Path.Contains('{') && result.Status != 200))
                        errors.Add($"{endpoint.Code} granted {result.Status} {result.Code}");
                }
            }
            Assert.True(errors.Count == 0, string.Join(", ", errors));
        }
        finally { store.Db.Updateable(initial).ExecuteCommand(); }
    }

    [Fact]
    public async Task WaveSixEndpointPolicyKeysAndRequestHistory()
    {
        await Login();
        var defaults = await Call("open-api/defaults");
        var update = defaults.DeepClone();
        update["rateLimitPerMin"] = 90;
        var changed = await Call("open-api/defaults", update, method: "PUT");
        defaults["version"] = Number(changed, "version");
        var tenant = await CreateTenant(2);
        await Switch(Id(tenant));
        Assert.Equal(90, Number(await Call("open-api/defaults"), "rateLimitPerMin"));
        var policy = (await Call("open-api/settings")).AsArray().Single(p => p!["code"]!.ToString() == "tenant.department.create")!;
        var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = Number(update, "rateLimitPerMin"), name = "Bridge",
            allowedScopes = new[] { "orgs.read", "tenant.department.create" } }, 201);
        var resource = "open-api/apps/" + Id(app);
        async Task Apply(bool enabled, bool maintenance, int? cap = null)
        {
            policy["enabled"] = enabled;
            policy["maintenance"] = maintenance;
            policy["rateLimitPerMin"] = cap;
            policy = await Call("open-api/settings/tenant.department.create", policy, method: "PUT");
        }
        try
        {
            Assert.Equal(90, Number(app, "rateLimitPerMin"));
            var parallel = await Call(resource + "/keys", new { }, 201);
            Assert.Equal(200, (await InvokeOpen(app, "orgs.read", parallel: parallel)).Status);
            var rotated = await Call(resource + "/rotate-secret?graceMinutes=5", method: "POST");
            var old = new JsonObject { ["key"] = new JsonObject { ["id"] = app["defaultKeyId"]!.ToString() },
                ["appSecret"] = app["appSecret"]!.ToString() };
            Assert.Equal(200, (await InvokeOpen(app, "orgs.read", parallel: old)).Status);
            var keys = await Call(resource + "/keys");
            Assert.Equal(3, keys.AsArray().Count);
            Assert.All(keys.AsArray(), key => Assert.StartsWith("Key · ", key!["keyLabel"]!.ToString()));
            Assert.DoesNotContain(parallel["appSecret"]!.ToString(), keys.ToString());
            await Call(resource + "/keys/" + Id(parallel["key"]!) + "/revoke", method: "POST");
            Assert.Equal(401, (await InvokeOpen(app, "orgs.read", parallel: parallel)).Status);
            Assert.Equal(200, (await InvokeOpen(rotated, "orgs.read")).Status);
            const string code = "tenant.department.create";
            Assert.Equal(ErrorCodes.OpenDisabled, (await InvokeOpen(rotated, code)).Code);
            await Apply(true, true);
            Assert.Equal(503, (await InvokeOpen(rotated, code)).Status);
            await Apply(true, false, 4);
            var input = new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "west", name = "West" };
            const string token = "create-west";
            Assert.Equal(400, (await InvokeOpen(rotated, code, input, "")).Status);
            var first = await InvokeOpen(rotated, code, input, token);
            Assert.True(first.Status == 201, first.Code);
            var again = await InvokeOpen(rotated, code, input, token);
            Assert.Equal(Id(first.Data!), Id(again.Data!));
            Assert.Equal(409, (await InvokeOpen(rotated, code, new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "east", name = "East" }, token)).Status);
            Assert.Equal(429, (await InvokeOpen(rotated, code, input)).Status);
            var log = (await Call("open-api/calls?reused=true&scope=" + code))["items"]![0]!;
            var callPath = "open-api/calls/" + Id(log);
            var detail = await Call(callPath);
            Assert.Equal(rotated["defaultKeyId"]!.ToString(), detail["keyId"]!.ToString());
            Assert.DoesNotContain("West", detail["requestSummary"]!.ToString());
            Assert.Equal(3, Number(await Call(callPath + "/attempts"), "total"));
        }
        finally
        {
            await Apply(false, false);
            await Switch("100000000000000");
            await Call("open-api/defaults", defaults, method: "PUT");
        }
    }

    [Fact]
    public async Task WaveSixBatchAttemptsAndTenantIsolation()
    {
        using var services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<Database>().Main;
        const string move = "tenant.employee.batch-transfer", detail = "tenant.employee.detail", create = "tenant.employee.create";
        const string update = "tenant.employee.update";
        var actions = new[] { move, detail, create, update };
        var policies = store.Rows<EndpointPolicy>().Where(p => actions.Contains(p.Code)).ToList();
        try
        {
            store.Db.Updateable<EndpointPolicy>().SetColumns(x => x.Enabled == true).Where(x => actions.Contains(x.Code)).ExecuteCommand();
            await NewOwner();
            var east = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "east", name = "East" }, 201));
            var west = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "west", name = "West" }, 201));
            var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Payroll", allowedScopes = new[] { move, create, detail, update, "users.read" },
                grants = new[] { new { code = "users.read", orgIds = new[] { west } } } }, 201);
            var request = new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "field01", realName = "Field", orgId = east };
            Assert.Equal(400, (await InvokeOpen(app, create, request with { posId = "0" }, "zero-position")).Status);
            var issued = await InvokeOpen(app, create, request, "create-user");
            Assert.True(issued.Status == 201, issued.Code);
            var user = Id(issued.Data!);
            Assert.Equal(400, (await InvokeOpen(app, update, request with { posId = null! }, "null-position", user)).Status);
            Assert.Equal(409, (await InvokeOpen(app, create, request, "create-user")).Status);
            Assert.Equal(0, Number((await InvokeOpen(app, "users.read")).Data!, "total"));
            var invalid = new { userIds = new[] { user, "999999" }, targetOrgId = west };
            for (var i = 0; i < 2; i++)
                Assert.Equal(404, (await InvokeOpen(app, move, invalid, "move-invalid")).Status);
            Assert.Equal(east, (await InvokeOpen(app, detail, id: user)).Data!["orgId"]!.ToString());
            var batches = await Call("open-api/batches?scope=" + move);
            Assert.Equal(2, Number(batches, "total"));
            var batch = batches["items"]![0]!;
            Assert.Equal(2, Number(batch, "attempt"));
            var call = "open-api/calls/" + Id(batch);
            Assert.Equal(2, Number(await Call(call + "/attempts"), "total"));
            var items = await Call(call + "/items");
            Assert.Equal(2, Number(items, "total"));
            Assert.All(items["items"]!.AsArray(), item => Assert.NotNull(item!["resourceType"]));
            Assert.Equal("Field", items["items"]!.AsArray().Single(i => i!["resourceId"]!.ToString() == user)!["resourceName"]!.ToString());
            Assert.Null(items["items"]!.AsArray().Single(i => i!["resourceId"]!.ToString() == "999999")!["resourceName"]);
            Assert.All(items["items"]!.AsArray(), item => Assert.Equal(404, Number(item!, "statusCode")));
            var change = new { userIds = new[] { user }, targetOrgId = west };
            var valid = await InvokeOpen(app, move, change, "apply-move");
            Assert.True(valid.Status == 200, $"{valid.Status} {valid.Code}");
            Assert.Equal(200, (await InvokeOpen(app, move, change, "apply-move")).Status);
            var reused = (await Call("open-api/calls?reused=true&scope=" + move))["items"]![0]!;
            Assert.Equal(1, Number(await Call("open-api/calls/" + Id(reused) + "/items"), "total"));
            Assert.Equal(1, Number((await InvokeOpen(app, "users.read")).Data!, "total"));
            await NewOwner(2);
            var other = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Partner", allowedScopes = new[] { detail } }, 201);
            Assert.Equal(404, (await InvokeOpen(other, detail, id: user)).Status);
            await Call(call, status: 404);
            await Call(call + "/items", status: 404);
        }
        finally { store.Db.Updateable(policies).ExecuteCommand(); }
    }

    [Fact]
    public async Task WaveSixPlatformTargetGrantsAndEndpointVisibility()
    {
        using var services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<Database>().Main;
        const string list = "platform.tenant.list", detail = "platform.tenant.detail";
        var policies = store.Rows<EndpointPolicy>().Where(p => p.Code == list || p.Code == detail).ToList();
        try
        {
            store.Db.Updateable<EndpointPolicy>().SetColumns(x => x.Enabled == true)
                .Where(x => x.Code == list || x.Code == detail).ExecuteCommand();
            await Login();
            Assert.Equal(72, (await Call("open-api/endpoints?allRealms=true")).AsArray().Count);
            var one = Id(await CreateTenant());
            var two = Id(await CreateTenant());
            var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Tenant reporting", allowedScopes = new[] { list, detail },
                grants = new[] { list, detail }.Select(code => new { code, tenantIds = new[] { one } }) }, 201);
            var result = await InvokeOpen(app, list);
            Assert.True(result.Status == 200, result.Code);
            Assert.Equal(1, Number(result.Data!, "total"));
            Assert.Equal(one, Id(result.Data!["items"]![0]!));
            Assert.Equal(200, (await InvokeOpen(app, detail, id: one)).Status);
            Assert.Equal(403, (await InvokeOpen(app, detail, id: two)).Status);
            await Switch(one);
            await Call("open-api/endpoints?allRealms=true", status: 403);
            await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Wrong realm", allowedScopes = new[] { list } }, 400);
        }
        finally { store.Db.Updateable(policies).ExecuteCommand(); }
    }

    [Fact]
    public async Task WaveSixSignedDictionaryAndFileLifecycle()
    {
        using var services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<Database>().Main;
        var scopes = OpenCatalog.All.Select(x => x.Code).Where(x => x.StartsWith("tenant.dictionary.") ||
            x.StartsWith("tenant.file.") || x == "dicts.read").ToArray();
        var policies = store.Rows<EndpointPolicy>().Where(p => scopes.Contains(p.Code)).ToList();
        try
        {
            store.Db.Updateable<EndpointPolicy>().SetColumns(x => x.Enabled == true)
                .Where(x => scopes.Contains(x.Code)).ExecuteCommand();
            await NewOwner();
            var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Integration", allowedScopes = scopes }, 201);
            async Task<JsonNode?> Run(string code, string? id = null, object? input = null)
            {
                var result = await InvokeOpen(app, "tenant." + code, input, id: id);
                Assert.True(result.Status is 200 or 201, $"{code} {result.Status} {result.Code}");
                return result.Data;
            }
            var dict = await Run("dictionary.create", input: new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code = "warehouse_type", name = "Warehouse" });
            var typeId = Id(dict!);
            await Run("dictionary.detail", typeId);
            await Run("dictionary.update", typeId, new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code = "warehouse_type", name = "Depot", version = Number(dict!, "version") });
            var item = new { ownerScope = "SYSTEM", label = "Region", value = "REGION", isDefault = false, orderNo = 0, status = 1 };
            var denied = await InvokeOpen(app, "tenant.dictionary.item.create", item, id: typeId);
            Assert.Equal((403, ErrorCodes.DictSystemForbidden), (denied.Status, denied.Code));
            var added = await Run("dictionary.item.create", typeId, item with { ownerScope = "TENANT" });
            Assert.Equal("TENANT", added!["ownerScope"]!.ToString());
            await Call("dict-items/" + Id(added), method: "DELETE");
            await Run("dictionary.delete", typeId);
            var file = await Run("file.upload");
            var fileId = Id(file!);
            await Run("file.download", fileId);
            await Run("file.remove", fileId);
            Assert.Equal(1, Number((await Run("file.trash"))!, "total"));
            await Run("file.restore", fileId);
            await Run("file.remove", fileId);
            await Run("file.purge", fileId);
            Assert.Equal(0, Number((await Run("file.trash"))!, "total"));
        }
        finally { store.Db.Updateable(policies).ExecuteCommand(); }
    }

    [Fact]
    public async Task WaveSixExpiredParallelKeyAndArchivedCallsStayIsolated()
    {
        await Login();
        var first = await CreateTenant(2);
        var second = await CreateTenant();
        await Switch(Id(first));
        var app = await Call("open-api/apps", new { status = 1, rateLimitPerMin = 100, name = "Partner", allowedScopes = new[] { "orgs.read" } }, 201);
        string keys = "open-api/apps/" + Id(app) + "/keys";
        await Call(keys, new { expiresAt = DateTimeOffset.UtcNow.AddDays(-1) }, 400);
        var parallel = await Call(keys, new { expiresAt = DateTimeOffset.UtcNow.AddDays(1) }, 201);
        using var services = host.Services.CreateScope();
        var database = services.ServiceProvider.GetRequiredService<Database>();
        var store = database.For(database.Main.Get<Tenant>(long.Parse(Id(first))));
        var key = store.Get<ApplicationKey>(long.Parse(Id(parallel["key"]!)));
        key.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        store.Save(key, key.Version);
        Assert.Equal(401, (await InvokeOpen(app, "orgs.read", parallel: parallel)).Status);
        Assert.Equal(200, (await InvokeOpen(app, "orgs.read")).Status);
        var appId = long.Parse(Id(app));
        var log = store.Rows<OpenApiCallLog>().First(c => c.AppId == appId && c.StatusCode == 200);
        log.CalledAt = DateTime.UtcNow.AddDays(-4000);
        log.Ip = "192.0.2.54";
        store.Save(log, log.Version);
        await Call("audit/archive-settings/run", new { });
        var filter = "open-api/calls?traceId=" + log.TraceId;
        Assert.Equal(0, Number(await Call(filter), "total"));
        Assert.Equal(1, Number(await Call(filter + "&source=ALL"), "total"));
        var detail = await Call("open-api/calls/" + log.Id);
        Assert.Equal("ARCHIVE", detail["source"]!.ToString());
        Assert.DoesNotContain(log.Ip, detail.ToString());
        await Switch(Id(second));
        Assert.Equal(0, Number(await Call(filter + "&source=ARCHIVE"), "total"));
        await Call("open-api/calls/" + log.Id, status: 404);
    }
}
