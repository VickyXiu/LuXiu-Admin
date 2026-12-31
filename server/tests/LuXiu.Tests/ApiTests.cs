using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;
using MySqlConnector;
using StackExchange.Redis;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

public sealed class Host : WebApplicationFactory<Program>
{
    public readonly string Root = Path.Combine(Path.GetTempPath(), "luxiu-" + Guid.NewGuid().ToString("N"));
    public string Password { get; init; } = Guid.NewGuid().ToString("N") + "!a1";
    public string? AmapEndpoint { get; init; }
    public bool UseDefaultCaptcha { get; init; }
    public bool CreateMainOnStartup { get; init; }
    private const string TestPrefix = "luxiu_test_";
    private readonly List<string> owned = [];
    // 同一夹具的多个测试宿主共享内存密钥环，避免向共享测试目录写入密钥。
    private readonly TestKeyRing keyRing = new();

    private sealed class TestKeyRing : IXmlRepository
    {
        private readonly System.Collections.Concurrent.ConcurrentBag<System.Xml.Linq.XElement> entries = [];
        public IReadOnlyCollection<System.Xml.Linq.XElement> GetAllElements() => entries.Select(x => new System.Xml.Linq.XElement(x)).ToArray();
        public void StoreElement(System.Xml.Linq.XElement element, string friendlyName) => entries.Add(new(element));
    }
    public bool UseMySql => Environment.GetEnvironmentVariable("LUXIU_TEST_MYSQL") == "1";
    private static MySqlConnectionStringBuilder Local() => new()
    {
        Server = "127.0.0.1", Port = uint.Parse(Environment.GetEnvironmentVariable("LUXIU_TEST_MYSQL_PORT") ?? "3306"), Pooling = false, AllowPublicKeyRetrieval = true,
        UserID = Environment.GetEnvironmentVariable("LUXIU_TEST_MYSQL_USER"),
        Password = Environment.GetEnvironmentVariable("LUXIU_TEST_MYSQL_PASSWORD")
    };
    public string NewDatabase(bool deferCreation = false)
    {
        var name = TestPrefix + Guid.NewGuid().ToString("N");
        var config = Local();
        using var connection = new MySqlConnection(config.ConnectionString);
        connection.Open();
        if (deferCreation)
        {
            using var check = new MySqlCommand("SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name=@db", connection);
            check.Parameters.AddWithValue("@db", name);
            Assert.Equal(0, Convert.ToInt32(check.ExecuteScalar()));
        }
        else
        {
            using var command = new MySqlCommand($"CREATE DATABASE `{name}` CHARACTER SET utf8mb4", connection);
            command.ExecuteNonQuery();
        }
        owned.Add(name);
        config.Database = name;
        config.Pooling = true;
        return config.ConnectionString;
    }
    public string SuperAccount => Services.GetRequiredService<IConfiguration>()["Bootstrap:Account"]!;
    public readonly string RedisNamespace = "luxiu:isolated:" + Guid.NewGuid().ToString("N");
    private readonly string signing = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
    private int redisPort;
    private string? main;
    internal Action<IServiceCollection>? TestServices { get; init; }
    internal bool AutomaticTasks { get; init; }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Root);
        if (AmapEndpoint != null)
            builder.UseSetting("Amap:BaseUrl", AmapEndpoint).UseSetting("Amap:IntervalMs", "5");
        if (TestServices != null) builder.ConfigureServices(TestServices);
        // 测试只加载输出目录中的公共文件，禁止从源码目录读取本机连接配置。
        builder.UseContentRoot(AppContext.BaseDirectory)
            .UseSetting("Web:Origins", "http://127.0.0.1:5174")
            .UseSetting("RuntimeLog:Scope", RedisNamespace.Replace(':', '-'))
            .UseSetting("Tenants:TickMs", "1000");
        builder.UseEnvironment("Testing").UseSetting("Jwt:Secret", signing).UseSetting("Storage:Directory", Root)
            .UseSetting("ConnectionStrings:Main", "")
            .UseSetting("Files:Root", Path.Combine(Root, "files"))
            .UseSetting("RuntimeLog:SpoolDirectory", Path.Combine(Root, "runtime-logs"))
            .UseSetting("Codegen:Enabled", "true")
            .UseSetting("Database:Initialization:CreateDatabase", CreateMainOnStartup.ToString())
            .UseSetting("Database:Initialization:InitializeTables", "true")
            .UseSetting("Database:Initialization:InitializeSeedData", "true")
            .UseSetting("Database:Initialization:AutoUpgrade", "true")
            .UseSetting("DataSource:DbType", "2")
            .UseSetting("DataSource:Url", $"Data Source={Path.Combine(Root, "main.db")};Pooling=False;Default Timeout=10")
            .UseSetting("Bootstrap:Password", Password).UseSetting("Redis:InMemory", "true")
            .UseSetting("Redis:Namespace", RedisNamespace);
        if (UseMySql)
        {
            var db = new MySqlConnectionStringBuilder(main ??= NewDatabase(CreateMainOnStartup));
            builder.UseSetting("DataSource:DbType", "0")
                .UseSetting("DataSource:Username", db.UserID)
                .UseSetting("DataSource:Password", db.Password);
            db.Remove("User ID");
            db.Remove("Password");
            builder.UseSetting("DataSource:Url", db.ConnectionString);
        }
        if (int.TryParse(Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT"), out var port) && port is >= 1024 and <= 65535)
        {
            redisPort = port;
            builder.UseSetting("Redis:InMemory", "false").UseSetting("Redis:Connection", "")
                .UseSetting("Redis:Host", "127.0.0.1").UseSetting("Redis:Port", port.ToString())
                .UseSetting("Redis:Username", "").UseSetting("Redis:Password", "");
        }

        // 在 Bootstrap 建表前核对最终生效的配置，避免环境变量或旧连接串把测试引向固定库。
        builder.ConfigureServices((context, services) =>
        {
            services.PostConfigure<KeyManagementOptions>(options => options.XmlRepository = keyRing);
            if (!UseDefaultCaptcha) services.AddSingleton<IModuleSeed>(new DisableChallengeForFixture());
            // 默认仅阻止周期计划注册。手动执行、区划同步仍使用真实 Quartz 作业和作用域。
            if (!AutomaticTasks)
                foreach (var service in services.Where(s => s.ImplementationType == typeof(TaskPlanHostedService)).ToArray())
                    services.Remove(service);
            Assert.Equal(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                Path.TrimEndingDirectorySeparator(context.HostingEnvironment.ContentRootPath));
            var cfg = context.Configuration;
            var type = cfg.GetValue<int>("DataSource:DbType");
            Assert.Equal(UseMySql ? 0 : 2, type);
            var resolved = StoragePaths.MainConnection(cfg, type);
            if (UseMySql)
            {
                var actual = new MySqlConnectionStringBuilder(resolved);
                Assert.Equal("127.0.0.1", actual.Server);
                Assert.Equal(Local().Port, actual.Port);
                Assert.Equal(new MySqlConnectionStringBuilder(main!).Database, actual.Database);
                Assert.Contains(actual.Database, owned);
            }
            else Assert.Equal(Path.Combine(Root, "main.db"), new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(resolved).DataSource);
            Assert.Equal(redisPort == 0, cfg.GetValue<bool>("Redis:InMemory"));
            Assert.Equal(RedisNamespace, cfg["Redis:Namespace"]);
        });
    }

    // 业务夹具在隔离库首次初始化时关闭验证码，专项测试保留真实初值。
    private sealed class DisableChallengeForFixture : IModuleSeed
    {
        public void Apply(Store main)
        {
            var row = main.Rows<Parameter>().First(p => p.Code == "captcha.enabled");
            if (row.Version != 0) return;
            row.DefaultValue = "0";
            main.Save(row, row.Version);
        }
    }

    internal static void SetParameter(IServiceProvider provider, string code, string value)
    {
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider;
        var row = service.GetRequiredService<Database>().Main.Rows<Parameter>().First(p => p.Code == code);
        service.GetRequiredService<ParameterService>().Save(row.Id, new ParameterInput(row.Code, row.Name, row.GroupCode,
            row.ValueType, value, row.IsTenantOverridable, row.IsSecret, row.Description, row.Version));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && owned.Count > 0)
        {
            using var connection = new MySqlConnection(Local().ConnectionString);
            connection.Open();
            foreach (var name in owned)
            {
                Assert.StartsWith(TestPrefix, name);
                Assert.True(Guid.TryParseExact(name[TestPrefix.Length..], "N", out _));
                using var command = new MySqlCommand($"DROP DATABASE IF EXISTS `{name}`", connection);
                command.ExecuteNonQuery();
            }
            owned.Clear();
        }
        if (disposing && redisPort != 0)
        {
            using var mux = ConnectionMultiplexer.Connect("127.0.0.1:" + redisPort);
            var db = mux.GetDatabase();
            var prefix = RedisNamespace + ":";
            var cursor = "0";
            do
            {
                var page = (RedisResult[])db.Execute("SCAN", cursor, "MATCH", prefix + "*", "COUNT", 256)!;
                cursor = page[0].ToString();
                var keys = ((RedisResult[])page[1]!).Select(k => k.ToString())
                    .Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).Select(k => (RedisKey)k).ToArray();
                if (keys.Length > 0) db.KeyDelete(keys);
            } while (cursor != "0");
            redisPort = 0;
        }
        if (!disposing || !Directory.Exists(Root)) return;
        // CAP 停止时最后一批 SQLite 异步读操作可能仍在释放文件句柄，网络卷的关闭通知还会稍后到达。
        for (var attempt = 0; ; attempt++)
        {
            try { Directory.Delete(Root, true); break; }
            catch (DirectoryNotFoundException) { break; }
            catch (IOException) when (attempt < 20) { Thread.Sleep(50); }
        }
    }
}

public partial class ApiTests : IClassFixture<Host>
{
    private readonly Host host;
    private readonly HttpClient api;
    public ApiTests(Host host)
    {
        this.host = host;
        api = host.CreateClient();
        api.BaseAddress = new Uri("http://localhost/api/v1/");
    }

    private async Task<JsonNode> Call(string path, object? body = null, int status = 200, string? method = null)
    {
        var req = new HttpRequestMessage(new HttpMethod(method ?? (body == null ? "GET" : "POST")), path);
        if (body != null) req.Content = JsonContent.Create(body);
        var response = await api.SendAsync(req);
        var result = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.True((int)response.StatusCode == status, $"{path} {response.StatusCode} {result["code"]} {result["message"]}");
        return status >= 400 ? result : result["data"]!;
    }

    private async Task<JsonNode> BrandFor(JsonNode tenant)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "auth/tenant-branding");
        request.Headers.Host = tenant["host"]!.ToString();
        using var response = await api.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var brand = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        Assert.Equal(Id(tenant), brand["tenantId"]!.ToString());
        Assert.True(brand["matched"]!.GetValue<bool>());
        Assert.False(brand.AsObject().ContainsKey("tenants"));
        Assert.False(brand.AsObject().ContainsKey("allowTenantSelect"));
        return brand;
    }

    private async Task AssertNoPublicTenants()
    {
        using var response = await api.GetAsync("auth/tenants");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<string> CreatePosition(string? code = null)
    {
        code ??= "job" + Guid.NewGuid().ToString("N")[..10];
        return Id(await Call("positions", new { code, name = code, sortNo = 0, status = 1 }, 201));
    }

    private void Token(JsonNode data) => api.DefaultRequestHeaders.Authorization =
        new("Bearer", data["accessToken"]!.ToString());
    private async Task Login() => Token(await Call("auth/login", new { account = host.SuperAccount, password = host.Password }));

    [Fact]
    public async Task LoginLogoutAndOpenApi()
    {
        await Call("auth/me", status: 401);
        await Login();
        Assert.Equal("0", (await Call("auth/me"))["tenant"]!["id"]!.GetValue<string>());
        await Call("auth/logout", new { });
        await Call("auth/me", status: 401);
        var document = await api.GetStringAsync("/swagger/v1/swagger.json");
        Assert.NotNull(JsonNode.Parse(document)!["paths"]!["/api/v1/auth/login"]);
        if (Environment.GetEnvironmentVariable("LUXIU_OPENAPI_OUTPUT") is { Length: > 0 } file)
            await File.WriteAllTextAsync(file, document);
    }
    private async Task<JsonNode> CreateTenant(int type = 1, string? password = null)
    {
        string code = "space" + Guid.NewGuid().ToString("N")[..10];
        return await Call("tenants", new { code, name = "企业" + code, tenantType = type, configId = code,
            status = 1, adminRealName = "Owner", grantedMenuIds = Flatten(await Call("tenant-packages/grantable-menus")).Select(Id).ToArray(),
            host = code + ".example.org", dbType = host.UseMySql ? 0 : 2,
            connection = type == 2 && host.UseMySql ? host.NewDatabase() : null, adminAccount = "owner", adminPassword = password }, 201);
    }

    private async Task Switch(string tenantId) => Token(await Call("auth/change-tenant", new { tenantId }));
    private static string Id(JsonNode data) => data["id"]!.GetValue<string>();

    [Fact]
    public async Task EffectivePreferencesFollowTenantAndBrandWithoutSettingsPermission()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        using var client = probe.api;
        Host.SetParameter(isolated.Services, "pagination.max_size", "41");
        await probe.Login();
        var system = await probe.Call("auth/me");
        var systemId = Id(system["tenant"]!);
        var brand = system["tenant"]!["title"]!.ToString();
        var a = await probe.CreateTenant();
        var b = await probe.CreateTenant(2);

        async Task Update(string code, string value)
        {
            var row = (await probe.Call("parameters?keyword=" + code))["items"]![0]!;
            await probe.Call("parameters/" + Id(row), new
            {
                isSecret = false, code, name = row["name"]!.ToString(), groupCode = row["groupCode"]!.ToString(),
                valueType = row["valueType"]!.ToString(), defaultValue = value,
                isTenantOverridable = true, version = Number(row, "version")
            }, method: "PUT");
        }
        async Task Change(JsonNode tenant, string title, int size)
        {
            var login = await probe.Call("auth/change-tenant", new { tenantId = Id(tenant) });
            probe.Token(login);
            Assert.Equal(title, login["user"]!["siteTitle"]!.ToString());
            Assert.Equal(size, Number(login["user"]!, "defaultPageSize"));
            Assert.Equal(41, Number(login["user"]!, "maxPageSize"));
        }
        await Update(ParameterSeed.SiteTitle, "全局门户");
        await Update(ParameterSeed.PageSize, "26");
        Assert.Equal(brand, (await probe.Call("auth/tenant-branding"))["title"]!.ToString());
        await Change(a, "全局门户", 26);
        await probe.OverridePolicy("site.title", "企业门户");
        await probe.OverridePolicy("pagination.defaultSize", "72");
        await probe.OverridePolicy("login.maxAttempts", "2", 403);
        var first = await probe.Call("auth/me");
        Assert.Equal("", first["tenant"]!["title"]!.ToString());
        Assert.Equal("企业门户", first["siteTitle"]!.ToString());
        Assert.Equal(41, Number(first, "defaultPageSize"));
        Assert.Equal(41, Number(await probe.Call("orgs"), "pageSize"));
        Assert.Equal(7, Number(await probe.Call("orgs?pageSize=7"), "pageSize"));
        await probe.Call("orgs?pageSize=42", status: 400);
        string orgId = Id(await probe.Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "office", name = "办公室" }, 201));
        string account = "member" + Guid.NewGuid().ToString("N");
        await probe.Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await probe.CreatePosition(), account, realName = "李明", orgId, initialPassword = isolated.Password }, 201);
        var owner = client.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal("企业门户", (await probe.BrandFor(a))["title"]!.ToString());
        Assert.Equal("全局门户", (await probe.BrandFor(b))["title"]!.ToString());
        var employee = await probe.Call("auth/login", new { account, tenantId = Id(a), password = isolated.Password });
        probe.Token(employee);
        Assert.Equal("企业门户", employee["user"]!["siteTitle"]!.ToString());
        Assert.Equal(41, Number(await probe.Call("auth/me"), "defaultPageSize"));
        await probe.Call("parameters", status: 403);
        client.DefaultRequestHeaders.Authorization = owner;
        await Change(b, "全局门户", 26);
        await probe.OverridePolicy("site.title", "独立门户");
        await probe.Switch(systemId);
        await Update(ParameterSeed.SiteTitle, "调整后门户");
        await Update(ParameterSeed.PageSize, "23");
        await Change(a, "企业门户", 41);
        var restored = await probe.Call("auth/me");
        Assert.Equal("企业门户", restored["siteTitle"]!.ToString());
        Assert.Equal(41, Number(restored, "defaultPageSize"));
        await Change(b, "独立门户", 23);
    }

    [Fact]
    public async Task SystemWorkspaceIsNotATenantAndRenewalUsesOptimisticConcurrency()
    {
        await Login();
        var me = await Call("auth/me");
        Assert.True(me["isSuperAdmin"]!.GetValue<bool>());
        Assert.Equal("0", me["tenantId"]!.ToString());
        Assert.Null(me["actingTenant"]);
        await Call("tenants/0/status", new { status = 2 }, 404, "PUT");
        await Call("tenants/0", status: 404, method: "DELETE");
        var t = await CreateTenant();
        var page = await Call("tenants?keyword=" + t["code"]);
        var item = Assert.Single(page["items"]!.AsArray())!;
        Assert.Equal(Id(t), Id(item));
        Assert.Null(item["isPlatform"]);
        Assert.Null((await Call("tenants/" + Id(t)))["isPlatform"]);
        await AssertNoPublicTenants();
        var brand = await BrandFor(t);
        Assert.Equal(Id(t), brand["tenantId"]!.ToString());
        var change = new { expireTime = DateTimeOffset.UtcNow.AddYears(1), version = 0 };
        var path = "tenants/" + Id(t) + "/expire-time";
        await Call(path, change, method: "PUT");
        await Call(path, change, 409, "PUT");
        await Call("tenants?keyword=space&page=1&pageSize=10");
        await Call("tenants?pageSize=101", status: 400);
    }

    [Fact]
    public async Task DictionaryAndSwitch()
    {
        await Login();
        var all = (await Call("dicts/all")).AsObject();
        var builtinCodes = new Dictionaries().HasData().Select(d => d.Code).Order().ToArray();
        Assert.Equal(builtinCodes, all.Select(p => p.Key).Order());
        Assert.Empty(all["oa_process_category"]!.AsArray());
        Assert.Equal("ENUM", all["gender"]![0]!["source"]!.ToString());
        var types = (await Call("dict-types?pageSize=100"))["items"]!.AsArray();
        var type = Id(types.Single(x => x!["code"]!.ToString() == "org_type")!);
        await Call("dict-types/" + type, status: 409, method: "DELETE");
        var t = await CreateTenant();
        var other = await CreateTenant(2);
        var old = api.DefaultRequestHeaders.Authorization;
        await Switch(Id(t));
        var current = api.DefaultRequestHeaders.Authorization;
        api.DefaultRequestHeaders.Authorization = old;
        await Call("auth/me", status: 401);
        api.DefaultRequestHeaders.Authorization = current;
        Assert.Equal(builtinCodes.Length, Number(await Call("dict-types"), "total"));
        Assert.Equal(type, Id(await Call("dict-types/" + type)));
        Assert.Equal(type, Id((await Call("dict-types?keyword=org_type"))["items"]![0]!));
        var item = await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId = type, label = "业务线", value = "601", extData = "{}" }, 201);
        Assert.Equal(6, (await Call("dicts/all"))["org_type"]!.AsArray().Count);
        await Switch(Id(other));
        Assert.Equal(5, (await Call("dicts/all"))["org_type"]!.AsArray().Count);
        await Call("dict-items/" + Id(item), status: 404);
        await Call("tenants");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var target = long.Parse(Id(other));
        Assert.True(db.For(target).Rows<AuditLog>().Any(a => a.Action == "CHANGE_TENANT" && a.TargetTenantId == target && a.OperatorId == SystemBranding.AdministratorId && a.StatusCode == 200));
    }
    private static IEnumerable<JsonNode> Flatten(JsonNode tree)
    {
        foreach (var node in tree.AsArray())
        {
            yield return node!;
            foreach (var child in Flatten(node!["children"]!)) yield return child;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TenantBoundaries(int type)
    {
        await Login();
        var first = await CreateTenant();
        var second = await CreateTenant(type);
        await Switch(Id(first));
        var dept = await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "HQ", name = "总部" }, 201);
        await Switch(Id(second));
        Assert.Equal(second["code"]!.ToString(), Assert.Single((await Call("orgs/tree")).AsArray())!["code"]!.ToString());
        await Call("orgs/" + Id(dept), status: 404);
        await Call("orgs/" + Id(dept), new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "HQ", name = "其他" }, 404, "PUT");
        await Call("orgs/" + Id(dept), status: 404, method: "DELETE");
        var local = await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "HQ", name = "分部" }, 201);
        Assert.Equal(2, (await Call("orgs/tree")).AsArray().Count);
        await Call("orgs/" + Id(local), status: 409, method: "DELETE");
        Assert.Equal(2, (await Call("orgs/tree")).AsArray().Count);
        await Switch(Id(first));
        Assert.Equal("总部", (await Call("orgs/" + Id(dept)))["name"]!.ToString());
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenant = db.Main.Get<Tenant>(long.Parse(Id(second)));
        Assert.Equal(type == 1 ? Store.MainConfigId : tenant.ConfigId, db.For(tenant).Db.CurrentConnectionConfig.ConfigId);
        if (type == 2)
        {
            if (host.UseMySql) Assert.Equal(SqlSugar.DbType.MySql, db.For(tenant).Db.CurrentConnectionConfig.DbType);
            else Assert.True(File.Exists(Path.Combine(host.Root, "tenant-" + tenant.ConfigId + ".db")));
            Assert.False(db.For(tenant).Db.DbMaintenance.IsAnyTable("sys_tenant", false));
        }
    }

    [Fact]
    public async Task BoundGrantsAndEmployeePassword()
    {
        await Login();
        var systemMenu = Id(Flatten(await Call("menus/my")).First(m => m["superAdminOnly"]!.GetValue<bool>()));
        var t = await CreateTenant();
        var tenantId = Id(t);
        Token(await Call("auth/login", new { account = "owner", password = t["initialPassword"]!.ToString(), tenantId }));
        await Call("roles", status: 403);
        Token(await Call("account/password", new { newPassword = host.Password }, method: "PUT"));
        var tree = Flatten(await Call("roles/grantable-menus")).ToList();
        Assert.DoesNotContain(tree, x => x["superAdminOnly"]!.GetValue<bool>());
        await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "bad", name = "角色", menuIds = new[] { systemMenu } }, 403);
        await Call("roles", new { dataScope = 4, sortNo = 0, status = 1, code = "bad", name = "角色", permissionCodes = new[] { "system.tenants.manage" } }, 403);
        await Call("dict-types/1000001", status: 404, method: "DELETE");
        var dept = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "rd", name = "研发中心" }, 201));
        var pos = Id(await Call("positions", new { sortNo = 0, status = 1, code = "mgr", name = "经理" }, 201));
        var view = Id(tree.Single(i => i["permissionCode"]!.ToString() == "user.view"));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "operator", name = "经办人", menuIds = new[] { view },
            dataScope = 5, customOrgIds = new[] { dept } }, 201));
        Assert.Equal(dept, (await Call("roles/" + role))["customOrgIds"]![0]!.GetValue<string>());
        var employee = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, account = "lin", realName = "林先生", phone = "13800008000",
            orgId = dept, posId = pos, roleIds = new[] { role } }, 201);
        var userId = Id(employee);
        Assert.Null(employee["passwordHash"]);
        Assert.Equal(role, (await Call("users/" + userId))["roleIds"]![0]!.GetValue<string>());
        await Call("roles/" + role, status: 409, method: "DELETE");
        await Call("users/" + userId + "/roles", new { roleIds = new[] { role } }, method: "PUT");
        var previous = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { account = "lin", password = employee["initialPassword"]!.ToString(), tenantId }));
        Assert.True((await Call("account/profile"))["mustChangePassword"]!.GetValue<bool>());
        Token(await Call("account/password", new { newPassword = host.Password }, method: "PUT"));
        var rows = (await Call("users"))["items"]!.AsArray();
        Assert.Single(rows);
        Assert.Equal("138****8000", rows[0]!["phone"]!.ToString());
        await Call("roles", status: 403);
        await Call("auth/change-tenant", new { tenantId = "0" }, 403);
        var employeeAuth = api.DefaultRequestHeaders.Authorization;
        api.DefaultRequestHeaders.Authorization = previous;
        Assert.NotNull((await Call("users/" + userId + "/reset-password", new { }))["temporaryPassword"]);
        api.DefaultRequestHeaders.Authorization = employeeAuth;
        await Call("auth/me", status: 401);
    }
    [Fact]
    public async Task CrudDictionaryAndLanguageFallback()
    {
        await Login();
        var all = await Call("dicts/all");
        Assert.Equal(new Dictionaries().HasData().Sum(group => group.Options.Length), all.AsObject().Sum(x => x.Value!.AsArray().Count));
        var readOnly = Id(all["gender"]![0]!);
        await Call("dict-items/" + readOnly, status: 409, method: "DELETE");
        api.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        Assert.Equal("Enabled", (await Call("dicts/all"))["common_status"]![0]!["label"]!.ToString());
        var code = "materials";
        var type = await Call("dict-types", new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code, name = "物料" }, 201);
        var dictTypeId = Id(type);
        await Call("dict-types/" + dictTypeId, new { sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1, code, name = "物料分类", version = 0 }, method: "PUT");
        var row = await Call("dict-items", new { orderNo = 0, status = 1, dictTypeId, label = "钢材", value = "A", isDefault = true,
            ownerScope = "SYSTEM", extData = "{\"thickness\":5}" }, 201);
        Assert.Equal("SYSTEM", row["ownerScope"]!.ToString());
        await Call("dict-items", new { isDefault = false, orderNo = 0, status = 1, dictTypeId, label = "纸", value = "A", ownerScope = "SYSTEM" }, 409);
        await Call("dict-items", new { ownerScope = "SYSTEM", isDefault = false, orderNo = 0, status = 1, dictTypeId, label = "纸", value = "B", extData = "!" }, 400);
        string path = "dict-items/" + Id(row);
        await Call(path, new { ownerScope = "SYSTEM", isDefault = false, orderNo = 0, status = 1, dictTypeId, label = "金属材料", value = "A", version = 0 }, method: "PUT");
        Assert.Equal("金属材料", (await Call("dicts/all"))[code]![0]!["label"]!.ToString());
        await Call("dict-types/" + dictTypeId, status: 409, method: "DELETE");
        await Call(path, method: "DELETE");
        await Call("dict-types/" + dictTypeId, method: "DELETE");
        Assert.Null((await Call("dicts/all"))[code]);
    }

    [Theory]
    [InlineData(0, "SYSTEM", "TENANT", 400, "DICT_OWNER_INVALID")]
    [InlineData(1, "TENANT", "SYSTEM", 403, "DICT_SYSTEM_FORBIDDEN")]
    [InlineData(2, "TENANT", "SYSTEM", 403, "DICT_SYSTEM_FORBIDDEN")]
    public async Task DictionaryItemRejectsMismatchedOwnerOnCreateAndUpdate(int kind, string owner, string wrong,
        int status, string code)
    {
        if (kind == 0) await Login();
        else await NewOwner(kind);
        var dictTypeId = Id((await Call("dict-types?keyword=org_type"))["items"]![0]!);
        var input = new { dictTypeId, ownerScope = wrong, label = "Scope", value = $"SCOPE{kind}", orderNo = 0, status = 1, isDefault = false };
        Assert.Equal(code, (await Call("dict-items", input, status))["code"]!.ToString());
        var row = await Call("dict-items", input with { ownerScope = owner }, 201);
        var path = "dict-items/" + Id(row);
        var edit = new { input.dictTypeId, input.ownerScope, label = "Changed", input.value, input.orderNo,
            input.status, input.isDefault, version = Rev(row) };
        Assert.Equal(code, (await Call(path, edit, status, "PUT"))["code"]!.ToString());
        var unchanged = await Call(path);
        Assert.Equal(owner, unchanged["ownerScope"]!.ToString());
        Assert.Equal(input.label, unchanged["label"]!.ToString());
        Assert.Equal(Rev(row), Rev(unchanged));
        var invalid = await Call("dict-items", input with { ownerScope = "OTHER" }, 400);
        Assert.Equal(ErrorCodes.DictOwnerInvalid, invalid["code"]!.ToString());
        await Call("dict-items", input with { ownerScope = "" }, 400);
        await Call("dict-items", new { input.dictTypeId, input.label, input.value, input.orderNo, input.status, input.isDefault }, 400);
        await Call(path, edit with { ownerScope = owner }, method: "PUT");
        await Call(path, method: "DELETE");
    }

    [Fact]
    public async Task DisablingDefaultDictionaryItemClearsTheFlagAndDoesNotDisplaceAnActiveDefault()
    {
        await NewOwner();
        const string code = "default_status";
        var dictTypeId = Id(await Call("dict-types", new { code, name = "Status", sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1 }, 201));
        var item = await Call("dict-items", new { ownerScope = "TENANT", dictTypeId, label = "A", value = "A", orderNo = 0, status = 1, isDefault = true }, 201);
        var path = "dict-items/" + Id(item);
        Assert.True((await Call("dicts/all"))[code]![0]!["isDefault"]!.GetValue<bool>());

        item["status"] = 2;
        var disabled = await Call(path, item, method: "PUT");
        Assert.False(disabled["isDefault"]!.GetValue<bool>());
        Assert.False((await Call(path))["isDefault"]!.GetValue<bool>());
        var other = await Call("dict-items", new { ownerScope = "TENANT", dictTypeId, label = "B", value = "B", orderNo = 1, status = 1, isDefault = true }, 201);
        var inactive = await Call("dict-items", new { ownerScope = "TENANT", dictTypeId, label = "C", value = "C", orderNo = 2, status = 2, isDefault = true }, 201);
        Assert.False(inactive["isDefault"]!.GetValue<bool>());
        disabled["status"] = 1;
        await Call(path, disabled, method: "PUT");
        var defaults = (await Call("dicts/all"))[code]!.AsArray().Where(i => i!["isDefault"]!.GetValue<bool>());
        Assert.Equal(Id(other), Id(Assert.Single(defaults)!));
    }

    [Fact]
    public async Task TenantDictionaryCrudAndRestart()
    {
        await Login();
        var t = await CreateTenant();
        var other = await CreateTenant();
        await Switch(Id(t));
        var typeId = Id((await Call("dict-types?keyword=employee_status"))["items"]![0]!);
        var local = await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId = typeId, label = "调休", value = "REST" }, 201);
        var path = "dict-items/" + Id(local);
        await Call(path, new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId = typeId, label = "调休中", value = "REST" }, method: "PUT");
        Assert.Equal("TENANT", (await Call(path))["ownerScope"]!.ToString());
        await Switch(Id(other));
        await Call(path, status: 404, method: "DELETE");
        await Call(path, status: 404);
        await Switch(Id(t));
        Assert.Equal(4, (await Call("dict-items?dictTypeId=" + typeId))["total"]!.GetValue<int>());
        await Call(path, method: "DELETE");
        Assert.Equal(3, (await Call("dicts/all"))["employee_status"]!.AsArray().Count);
        using var scope = host.Services.CreateScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<Bootstrap>();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var menuCount = db.Main.Rows<Menu>().Count();
        var privateTypes = db.For(db.Main.Get<Tenant>(long.Parse(Id(t)))).Rows<DictType>().Where(d => d.TenantId != Store.System).ToList()
            .Select(t => (t.Id, t.TenantId, t.Code)).Order().ToArray();
        bootstrap.Initialize();
        Assert.Equal(menuCount, db.Main.Rows<Menu>().Count());
        Assert.Equal(new Dictionaries().HasData().Select(d => d.Code).Order(),
            db.Main.Rows<DictType>().Where(t => t.TenantId == Store.System && t.SysFlag == "Y")
                .Select(t => t.Code).ToList().Order());
        Assert.Equal(privateTypes, db.For(db.Main.Get<Tenant>(long.Parse(Id(t)))).Rows<DictType>().Where(d => d.TenantId != Store.System).ToList()
            .Select(t => (t.Id, t.TenantId, t.Code)).Order().ToArray());
        Assert.Equal(new Dictionaries().HasData().Sum(group => group.Options.Length), db.Main.Rows<DictItem>().Count());
    }

    [Fact]
    public async Task EditDatabasePreservesCredentialsAndSharesTheGlobalMenu()
    {
        await Login();
        var tenant = await CreateTenant(2);
        var tenantId = Id(tenant);
        var configId = tenant["configId"]!.ToString();
        var updated = await Call("tenants/" + tenantId, new { status = 1, code = configId, name = "东南", configId,
            tenantType = 2, dbType = host.UseMySql ? 0 : 2, connection = "", slaveConnections = "", version = 0 }, method: "PUT");
        Assert.Equal("******", updated["connection"]!.ToString());
        var page = await Call("menus", new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, code = "learn", title = "学习", menuType = "ROUTE",
            superAdminOnly = false, routePath = "/learn" }, 201);
        var menuId = Id(page);
        await Call("menus/" + menuId, new { visible = true, keepAlive = false, affixTab = false, parentId = 0L, sortNo = 0, status = 1, code = "learn", title = "学习资料", menuType = "ROUTE",
            superAdminOnly = false, routePath = "/learn", version = 0 }, method: "PUT");
        await Switch(tenantId);
        Assert.Equal("学习资料", (await Call("menus/" + menuId))["title"]!.ToString());
        Assert.Contains(Flatten(await Call("menus/my")), x => Id(x) == menuId);
        await Switch(Store.System.ToString());
        await Call("menus/" + menuId, method: "DELETE");
        await Call("menus/" + menuId, status: 404);
    }
    [Fact]
    public async Task EmployeeAndRoleLifecycle()
    {
        await Login();
        var tenant = await CreateTenant();
        await Switch(Id(tenant));
        string dept = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "hq", name = "总部" }, 201));
        string sub = Id(await Call("orgs", new { orgType = "301", status = 1, sortNo = 0, code = "sub", name = "下级", parentId = dept }, 201));
        await Call("orgs/" + dept, new { orgType = "301", status = 1, sortNo = 0, code = "hq", name = "总部", parentId = sub }, 400, "PUT");
        var position = Id(await Call("positions", new { sortNo = 0, status = 1, code = "engineer", name = "工程师" }, 201));
        await Call("positions/" + position, new { sortNo = 0, status = 1, code = "engineer", name = "工程师二级", version = 0 }, method: "PUT");
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "dept", name = "部门负责人", dataScope = 2 }, 201));
        await Call("roles/" + role, new { sortNo = 0, status = 1, code = "dept", name = "部门负责人", dataScope = 2, version = 0,
            permissionCodes = new[] { "user.view" } }, method: "PUT");
        var user = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, account = "head", realName = "负责人", orgId = dept, posId = position,
            initialPassword = host.Password, roleIds = new[] { role } }, 201);
        Assert.Null(user["initialPassword"]);
        await Call("users/" + Id(user), new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, account = "head", realName = "部门负责人", orgId = dept,
            posId = position, version = 0 }, method: "PUT");
        var child = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "staff", realName = "员工", orgId = sub }, 201);
        var owner = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId = Id(tenant), account = "head", password = host.Password }));
        Assert.Equal(2, (await Call("users"))["total"]!.GetValue<int>());
        await Call("users/" + Id(child), status: 403, method: "DELETE");
        api.DefaultRequestHeaders.Authorization = owner;
        await Call("positions/" + position, status: 409, method: "DELETE");
        await Call("users/" + Id(child), method: "DELETE");
        await Call("users/" + Id(user), method: "DELETE");
        await Call("roles/" + role, method: "DELETE");
        await Call("positions/" + position, method: "DELETE");
        await Call("orgs/" + sub, method: "DELETE");
        await Call("orgs/" + dept, status: 409, method: "DELETE");
        Assert.Equal(2, (await Call("orgs/tree")).AsArray().Count);
    }

    [Fact]
    public async Task UsedLocalDictionaryAndTenantLifecycle()
    {
        await Login();
        string id = Id(await CreateTenant());
        await Switch(id);
        string typeId = Id((await Call("dict-types?keyword=org_type"))["items"]![0]!);
        var item = await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId = typeId, label = "分支", value = "911" }, 201);
        var parentId = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, name = "总部", code = "HQ" }, 201));
        string org = Id(await Call("orgs", new { status = 1, sortNo = 0, name = "分部", code = "A1", orgType = "911", parentId }, 201));
        await Call("dict-items/" + Id(item), status: 409, method: "DELETE");
        await Call("orgs/" + org, method: "DELETE");
        await Call("dict-items/" + Id(item), method: "DELETE");
        await Switch(Store.System.ToString());
        await Call("tenants/" + id + "/status", new { status = 2, version = 0 }, method: "PUT");
        await Call("auth/change-tenant", new { tenantId = id }, 403);
        await Call("tenants/" + id, method: "DELETE");
        await Call("tenants/" + id, status: 404);
    }
}
