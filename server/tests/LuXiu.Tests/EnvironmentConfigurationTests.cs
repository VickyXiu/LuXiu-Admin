using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using LuXiu.Core;
using LuXiu.Application;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using Xunit;

public class EnvironmentConfigurationTests
{
    private static IConfigurationRoot Files(params string[] files)
    {
        var builder = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory);
        foreach (var file in files) builder.AddJsonFile(file);
        return builder.Build();
    }

    [Theory]
    [InlineData("Development", "luxiu_dev", "luxiu:dev", 5180, 5173)]
    [InlineData("Testing", "luxiu_test", "luxiu:test", 8180, 5174)]
    [InlineData("Production", "luxiu", "luxiu:prod", 9180, 5175)]
    public void DeploymentOverridesAreResolvedWithoutPrivateFiles(string environment, string database,
        string prefix, int port, int clientPort)
    {
        var baseline = Files("appsettings.json");
        Assert.Empty(baseline["Bootstrap:Password"]!);
        Assert.Empty(baseline["Jwt:Secret"]!);
        Assert.Empty(baseline["DataSource:Username"]!);
        Assert.Empty(baseline["DataSource:Password"]!);
        Assert.Equal("luxiu", new MySqlConnectionStringBuilder(StoragePaths.MainConnection(baseline, 0)).Database);
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.RedisOptions(baseline));
        var cfg = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory).AddJsonFile("appsettings.json")
            .AddCommandLine([$"--DataSource:Url=Server=127.0.0.1;Port=3306;Database={database};",
                "--Redis:Host=127.0.0.1", $"--Redis:Namespace={prefix}", $"--Server:Port={port}",
                $"--Web:Origins=http://127.0.0.1:{clientPort}",
                $"--Tenants:TickMs={(environment == "Testing" ? 1000 : 60000)}"]).Build();
        HostConfiguration.ValidateEnvironmentTargets(cfg, environment);
        Assert.Equal("0", cfg["DataSource:DbType"]);
        var address = new MySqlConnectionStringBuilder(cfg["DataSource:Url"]!);
        Assert.Empty(address.UserID);
        Assert.Empty(address.Password);
        // 仅构造驱动参数，不打开配置中指向的连接。
        var effective = new MySqlConnectionStringBuilder(StoragePaths.MainConnection(cfg, 0));
        Assert.Equal(database, effective.Database);
        Assert.Equal(cfg["DataSource:Username"], effective.UserID);
        Assert.Equal(prefix, cfg["Redis:Namespace"]);
        var redis = HostConfiguration.RedisOptions(cfg);
        Assert.Equal("127.0.0.1:6379", Assert.Single(redis.EndPoints).ToString());
        Assert.Equal(3000, redis.ConnectTimeout);
        Assert.Equal(3000, redis.AsyncTimeout);
        Assert.Equal(3000, redis.SyncTimeout);
        Assert.Equal($"http://127.0.0.1:{port}", HostConfiguration.ListenUrl(cfg));
        Assert.Equal(environment == "Testing" ? 1000 : 60000, cfg.GetValue<int>("Tenants:TickMs"));
        Assert.False(cfg.GetValue<bool>("Database:Initialization:AutoUpgrade"));
        Assert.Equal("UTC", cfg["Json:TimeZone"]);
        Assert.Equal($"http://127.0.0.1:{clientPort}", Assert.Single(HostConfiguration.Origins(cfg)));
        Assert.Equal("1", cfg["SnowId:WorkerId"]);
        Assert.Null(cfg["Snowflake:WorkerId"]);
        Assert.Empty(cfg["Bootstrap:Password"]!);
    }

    [Fact]
    public void SharedConfigurationDoesNotAuthorizeInitialization()
    {
        var cfg = Files("appsettings.json").GetSection("Database:Initialization");
        foreach (var flag in new[] { "AutoUpgrade", "CreateDatabase", "ExitAfterInitialization", "PreviewOnly" })
            Assert.False(cfg.GetValue<bool>(flag));
        Assert.False(cfg.GetValue<bool>("InitializeTables"));
        Assert.False(cfg.GetValue<bool>("InitializeSeedData"));
    }

    [Fact]
    public void ProductionRequiresAnIndependentSigningKeyBeforeAccessingServices()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Production", ContentRootPath = AppContext.BaseDirectory,
                Args = [$"--Storage:Directory={root}", "--Redis:Host=127.0.0.1", "--Redis:Namespace=isolated",
                    "--DataSource:DbType=2", "--DataSource:Url=Data Source=:memory:"]
            });
            builder.Configuration["Jwt:Secret"] = "";
            var error = Assert.Throws<InvalidOperationException>(() => builder.AddInfrastructure());
            Assert.Contains("Jwt", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void BuildIncludesOnlySharedConfiguration()
    {
        var names = Directory.GetFiles(AppContext.BaseDirectory, "appsettings*.json")
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal("appsettings.json", Assert.Single(names));
    }

    [Fact]
    public void WorkerIdHonorsSourcePriorityDuringRename()
    {
        var config = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Snowflake:WorkerId"] = "23" });
        Assert.Equal(23, InfrastructureRegistration.ResolveWorkerId(config.Build()));
        config.AddCommandLine(["--SnowId:WorkerId=31"]);
        Assert.Equal(31, InfrastructureRegistration.ResolveWorkerId(config.Build()));
        config.AddCommandLine(["--SnowId:WorkerId=0", "--Snowflake:WorkerId=4"]);
        Assert.Throws<InvalidOperationException>(() => InfrastructureRegistration.ResolveWorkerId(config.Build()));
        config.AddCommandLine(["--SnowId:WorkerId=64"]);
        Assert.Throws<InvalidOperationException>(() => InfrastructureRegistration.ResolveWorkerId(config.Build()));
    }

    [Fact]
    public void CaptchaDefaultsAndTtlAreReadFromTheDatabase()
    {
        using var host = new Host { UseDefaultCaptcha = true };
        using var scope = host.Services.CreateScope();
        var captcha = scope.ServiceProvider.GetRequiredService<Captchas>();
        Assert.True(captcha.Enabled);
        Assert.Equal(120, captcha.Issue().ExpiresIn);
        Assert.Throws<Fault>(() => captcha.Validate(null, null));
        Host.SetParameter(host.Services, "captcha.ttl_seconds", "45");
        Host.SetParameter(host.Services, "captcha.enabled", "0");
        using var next = host.Services.CreateScope();
        var updated = next.ServiceProvider.GetRequiredService<Captchas>();
        Assert.Equal(45, updated.Issue().ExpiresIn);
        Assert.False(updated.Enabled);
        updated.Validate(null, null);
    }

    [Fact]
    public async Task FirstInitializationAndCaptchaUseIsolatedDatabase()
    {
        using var host = new Host { UseDefaultCaptcha = true };
        var password = host.Password;
        using var first = host.CreateClient();
        const string branding = "/api/v1/auth/tenant-branding";
        const string login = "/api/v1/auth/login";
        var input = new { account = host.SuperAccount, password };
        Assert.True((await first.GetFromJsonAsync<JsonNode>(branding))!["data"]!["captchaEnabled"]!.GetValue<bool>());
        using var missing = await first.PostAsJsonAsync(login, input);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("CAPTCHA_REQUIRED", (await missing.Content.ReadFromJsonAsync<JsonNode>())!["code"]!.ToString());

        // 同一隔离库再次执行初始化，即便传入不同初始密码，也必须保留原密码。
        Host.SetParameter(host.Services, "captcha.enabled", "0");
        var replacement = Guid.NewGuid().ToString("N");
        using var restarted = host.WithWebHostBuilder(builder => builder
            // 原宿主仍持有同一测试库，两个 TestServer 共用进程内的唯一发号器。
            .UseSetting("SnowId:WorkerPrefix", "restart")
            .UseSetting("Bootstrap:Password", replacement));
        using var second = restarted.CreateClient();
        Assert.Equal(replacement, restarted.Services.GetRequiredService<IConfiguration>()["Bootstrap:Password"]);
        Assert.False((await second.GetFromJsonAsync<JsonNode>(branding))!["data"]!["captchaEnabled"]!.GetValue<bool>());
        using var accepted = await second.PostAsJsonAsync(login, input);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("custom")]
    [InlineData("legacy")]
    public async Task SystemIdentityIsSeededOnce(string scenario)
    {
        using var host = new Host();
        var defaults = Files("appsettings.json").GetSection("Bootstrap");
        var custom = scenario == "custom";
        var account = scenario switch
        {
            "legacy" => "admin",
            "custom" => "Ops_1.staff-5",
            _ => defaults.RequiredText("Account")
        };
        var name = custom ? "林远" : defaults.RequiredText("RealName");
        var display = new[] { "Title", "ViceTitle", "Watermark" };
        var expected = display.Select(key => custom ? "北辰 " + key : defaults[key] ?? "").ToArray();
        using var first = host.WithWebHostBuilder(b =>
        {
            if (scenario != "default") b.UseSetting("Bootstrap:Account", " " + account + " ");
            if (!custom) return;
            b.UseSetting("Bootstrap:RealName", " " + name + " ")
                .UseSetting("Bootstrap:NickName", "小林").UseSetting("Bootstrap:Gender", "2")
                .UseSetting("Bootstrap:Phone", "12345").UseSetting("Bootstrap:Email", "owner@example.invalid")
                .UseSetting("Bootstrap:Avatar", "/assets/profile.png");
            for (int i = 0; i < display.Length; i++) b.UseSetting("Bootstrap:" + display[i], expected[i]);
        });

        async Task<User> Check(IServiceProvider provider, HttpClient client)
        {
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { account, password = host.Password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var session = (await login.Content.ReadFromJsonAsync<JsonNode>())!["data"]!;
            client.DefaultRequestHeaders.Authorization = new("Bearer", session["accessToken"]!.ToString());
            var me = (await client.GetFromJsonAsync<JsonNode>("/api/v1/auth/me"))!["data"]!;
            Assert.True(me["isSuperAdmin"]!.GetValue<bool>());
            Assert.True(account == me["account"]!.ToString() && name == me["realName"]!.ToString());
            var brand = (await client.GetFromJsonAsync<JsonNode>("/api/v1/auth/tenant-branding"))!["data"]!;
            Assert.Equal(expected, new[] { "title", "viceTitle", "watermark" }.Select(k => brand[k]!.ToString()));
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            var tenant = db.Workspace(Store.System);
            var store = db.For(tenant);
            Assert.Equal(1, store.Rows<User>().Count(u => u.AccountType == 999));
            var user = store.Get<User>(tenant.AdminUserId);
            Assert.True(user.Account == account && user.RealName == name);
            Assert.True(user.NickName == (custom ? "小林" : "") && user.Gender == (custom ? 2 : null));
            Assert.True(user.Phone == (custom ? "12345" : "") && user.Email == (custom ? "owner@example.invalid" : ""));
            Assert.True(user.Avatar == (custom ? "/assets/profile.png" : ""));
            return user;
        }

        using var original = first.CreateClient();
        var before = await Check(first.Services, original);
        await first.DisposeAsync();
        using var next = host.WithWebHostBuilder(b => b.UseSetting("Bootstrap:Account", Guid.NewGuid().ToString("N"))
            .UseSetting("Bootstrap:RealName", "变更后姓名").UseSetting("Bootstrap:Password", Guid.NewGuid().ToString("N"))
            .UseSetting("Bootstrap:Gender", "invalid").UseSetting("Bootstrap:Title", ""));
        using var restarted = next.CreateClient();
        var after = await Check(next.Services, restarted);
        Assert.Equal(before.Id, after.Id);
        Assert.True(before.PasswordHash == after.PasswordHash && before.SecurityStamp == after.SecurityStamp);
    }

    [Fact]
    public void InvalidBootstrapDoesNotLeavePartialSystemRecords()
    {
        using var host = new Host();
        using var first = host.WithWebHostBuilder(b => b.UseSetting("Database:Initialization:InitializeSeedData", "false"));
        using var scope = first.Services.CreateScope();
        var cfg = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var init = scope.ServiceProvider.GetRequiredService<Bootstrap>();
        cfg["Database:Initialization:InitializeSeedData"] = "true";
        var users = db.Main;
        foreach (var (field, bad) in new (string, string?)[]
        {
            ("Account", null), ("RealName", " "), ("Password", ""),
            ("Account", "bad/value"), ("Gender", "3"), ("Email", "invalid"), ("Phone", "*****"),
            ("Avatar", new string('a', 513)), ("NickName", new string('a', 65)),
            ("Title", new string('a', 121)), ("ViceTitle", new string('a', 181)),
            ("Watermark", new string('a', 121))
        })
        {
            var key = "Bootstrap:" + field;
            var value = cfg[key];
            cfg[key] = bad;
            var error = Assert.Throws<InvalidOperationException>(init.Initialize);
            Assert.Contains("Bootstrap__" + field, error.Message);
            Assert.DoesNotContain(host.Password, error.Message);
            Assert.False(db.Main.Rows<Tenant>().Any());
            Assert.False(db.Main.Rows<SystemBranding>().Any());
            Assert.Equal(0, users.Rows<User>().Count());
            Assert.Equal(0, db.Main.Rows<Parameter>().Count());
            cfg[key] = value;
        }
        using var clean = first.Services.CreateScope();
        clean.ServiceProvider.GetRequiredService<Bootstrap>().Initialize();
        var reloaded = clean.ServiceProvider.GetRequiredService<Database>();
        var system = reloaded.Workspace(Store.System);
        Assert.Equal(1, reloaded.For(system).Rows<User>().Count(u => u.AccountType == 999));
        Assert.Equal(102, reloaded.Main.Rows<Parameter>().Count());
    }

    [Fact]
    public void FreshDatabaseAndRestoreUseBuiltInsWithoutSeedConfiguration()
    {
        var settings = Files("appsettings.json");
        foreach (var path in new[] { "Captcha", "Branding", "Mail", "Web:PublicOrigin", "Files:PreviewMediaTypes",
            "Files:ProbeTimeoutMs", "ExcelImport", "Pagination", "Localization:MaxInterfaceTextLength", "Printing", "Reporting",
            "Notifications:AllowedWebhookOrigins", "LogArchive:RunAt", "LogArchive:Zone", "LogArchive:BatchSize",
            "LogArchive:MaxRunSeconds", "Notice:BatchSize", "ParameterSeed", "LogArchive:InitialPolicy", "Notifications:InitialRule", "OpenApi",
            "Tenants:ReminderDays", "Tenants:ReminderChannel", "Localization:DefaultLanguageCode",
            "Localization:DefaultLanguageName", "Localization:DefaultLanguageDirection", "Bootstrap:Gender",
            "Bootstrap:ViceTitle", "Bootstrap:Watermark", "Bootstrap:NickName", "Bootstrap:Phone",
            "Bootstrap:Email", "Bootstrap:Avatar" })
            Assert.False(settings.GetSection(path).Exists(), path);

        using var host = new Host { UseDefaultCaptcha = true };
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var system = db.Workspace(Store.System);
        services.GetRequiredService<Access>().Load(db.For(system).Get<User>(system.AdminUserId), system);
        var parameters = services.GetRequiredService<ParameterService>();
        var rows = db.Main.Rows<Parameter>().ToList().ToDictionary(p => p.Code);
        Assert.Equal(102, rows.Count);
        Assert.Equal("300", rows["oa.remind_seconds"].DefaultValue);
        Assert.Equal("60000", rows["oa.sla_scan_ms"].DefaultValue);
        Assert.Equal("4", rows["oa.webhook_retries"].DefaultValue);
        Assert.All(rows.Values, row => Assert.Equal(row.DefaultValue, parameters.Detail(row.Id).BuiltInValue));
        Assert.Equal("7,1", rows["tenant.expiry_reminder_days"].DefaultValue);
        Assert.Equal("BOTH", rows["tenant.expiry_reminder_channel"].DefaultValue);
        foreach (var (key, changed, expected) in new[] { (ParameterSeed.Attempts, "7", "5"),
            ("auth.logout_mode", "CURRENT", "BOTH"), (ParameterSeed.SiteTitle, "Portal", "LuXiu") })
        {
            var row = rows[key];
            row.DefaultValue = changed;
            var updated = db.Main.Save(row, row.Version);
            Assert.Equal(changed, parameters.Detail(updated.Id).DefaultValue);
            Assert.Equal(expected, parameters.Detail(updated.Id).BuiltInValue);
        }
        var language = db.Main.Rows<Language>().First(l => l.IsDefault);
        Assert.Equal(("zh-CN", "简体中文", "LTR"), (language.Code, language.Name, language.Direction));
        var policy = db.Main.Rows<LogArchiveSetting>().First();
        Assert.True(policy.AutoArchiveEnabled);
        Assert.True(policy.AuditEnabled);
        Assert.True(policy.RuntimeEnabled);
        Assert.True(policy.OpenApiEnabled);
        Assert.True(policy.TaskEnabled);
        Assert.Equal((90, 30, 90, 30), (policy.AuditRetentionDays, policy.RuntimeRetentionDays, policy.OpenApiRetentionDays, policy.TaskRetentionDays));
        var api = db.Main.Rows<OpenDefaults>().First();
        Assert.Equal((300, 90, 1440, 3, 100), (api.RateLimitPerMin, api.KeyLifetimeDays, api.IdempotencyMinutes, api.RetryLimit, api.BatchLimit));
        var rules = services.GetRequiredService<NotificationRuleService>().List();
        Assert.Equal(NotificationPolicy.Types, rules.Select(rule => rule.BusinessType));
        Assert.All(rules, rule =>
        {
            Assert.True(rule.Enabled && rule.InboxEnabled);
            Assert.Equal(rule.BusinessType == "TENANT_EXPIRY", rule.EmailEnabled);
            Assert.False(rule.WebhookEnabled || rule.HasWebhookUrl || rule.ReminderEnabled);
            Assert.Equal((0, 24, "Asia/Shanghai", 60, 3), (rule.WorkdayStartHour, rule.WorkdayEndHour,
                rule.TimeZoneId, rule.ReminderIntervalMinutes, rule.DailyReminderLimit));
        });
    }

    [Fact]
    public void ParameterSeedsFillOnlyMissingValuesAndRespectTenantOverrides()
    {
        using var host = new Host();
        using var first = host.WithWebHostBuilder(b => b
            .UseSetting("LogArchive:InitialPolicy:AuditRetentionDays", "93")
            .UseSetting("Notifications:InitialRule:DailyReminderLimit", "6")
            .UseSetting("ParameterSeed:SiteTitle", "区域门户").UseSetting("ParameterSeed:DefaultPageSize", "27")
            .UseSetting("ParameterSeed:MaxUploadMB", "13").UseSetting("ParameterSeed:LoginMaxAttempts", "7")
            .UseSetting("ParameterSeed:LoginLockMinutes", "12").UseSetting("ParameterSeed:PasswordMinLength", "11"));
        using var scope = first.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Database>();
        var cfg = services.GetRequiredService<IConfiguration>();
        var system = db.Workspace(Store.System);
        services.GetRequiredService<Access>().Load(db.For(system).Get<User>(system.AdminUserId), system);
        var parameters = services.GetRequiredService<ParameterService>();
        Parameter Row(string code) => db.Main.Rows<Parameter>().First(p => p.Code == code);
        Assert.Equal("区域门户", Row("site.title").DefaultValue);
        Assert.Equal(27, parameters.DefaultPageSize(100));
        Assert.Equal(13 * 1024 * 1024, parameters.MaxFileBytes());
        Assert.Equal("7", Row(ParameterSeed.Attempts).DefaultValue);
        Assert.Equal("12", Row(ParameterSeed.LockMinutes).DefaultValue);
        Assert.Equal(11, parameters.PasswordLength);
        Assert.Equal(93, db.Main.Rows<LogArchiveSetting>().First().AuditRetentionDays);
        var rules = services.GetRequiredService<NotificationRuleService>();
        var kind = NotificationPolicy.Types.First();
        Assert.Throws<Fault>(() => rules.Save(kind, new RuleInput()));
        var saved = db.Main.Rows<NotificationRule>().Single(rule => rule.BusinessType == kind);
        Assert.Equal(5, rules.List().Length);
        Assert.All(rules.List(), rule => Assert.Equal(6, rule.DailyReminderLimit));
        saved.DailyReminderLimit = 7;
        db.Main.Save(saved, saved.Version);
        cfg["Notifications:InitialRule:DailyReminderLimit"] = "8";
        cfg["LogArchive:InitialPolicy:AuditRetentionDays"] = "121";
        var cap = Row("pagination.max_size");
        parameters.Save(cap.Id, new ParameterInput(cap.Code, cap.Name, cap.GroupCode, cap.ValueType, "41", cap.IsTenantOverridable, cap.IsSecret, Version: cap.Version));
        Assert.Equal("41", parameters.Override(ParameterSeed.PageSize, new OverrideValue("58")).EffectiveValue);
        Assert.Throws<Fault>(() => parameters.Override(ParameterSeed.SiteTitle, new OverrideValue(" ")));
        foreach (var key in new[] { ParameterSeed.Attempts, ParameterSeed.LockMinutes })
        {
            var item = Row(key);
            var bad = new ParameterInput(key, item.Name, item.GroupCode, item.ValueType, "0", item.IsTenantOverridable, item.IsSecret);
            Assert.Equal(ErrorCodes.ParameterInvalid, Assert.Throws<Fault>(() => parameters.Save(item.Id, bad)).Code);
        }
        parameters.Override(ParameterSeed.PageSize, new OverrideValue("37"));
        Assert.Equal(37, parameters.DefaultPageSize(100));
        var row = Row(ParameterSeed.PageSize);
        row.DefaultValue = "32";
        db.Main.Save(row, row.Version);
        cfg["ParameterSeed:DefaultPageSize"] = "31";
        cfg["ParameterSeed:SiteTitle"] = "忽略此配置";
        cfg["ParameterSeed:LoginMaxAttempts"] = null;
        var bootstrap = services.GetRequiredService<Bootstrap>();
        bootstrap.Initialize();
        Assert.Equal("区域门户", Row("site.title").DefaultValue);
        Assert.Equal(93, db.Main.Rows<LogArchiveSetting>().First().AuditRetentionDays);
        var existingRules = rules.List();
        Assert.Equal(5, existingRules.Length);
        Assert.All(existingRules, r => Assert.Equal(r.BusinessType == kind ? 7 : 6, r.DailyReminderLimit));
        Assert.Equal("7", Row(ParameterSeed.Attempts).DefaultValue);
        Assert.Equal("32", Row(ParameterSeed.PageSize).DefaultValue);
        Assert.Equal(32, parameters.DefaultPageSize(100));

        db.Main.Db.Deleteable<Parameter>().Where(p => p.Code == ParameterSeed.Attempts).ExecuteCommand();
        cfg["ParameterSeed:LoginMaxAttempts"] = "0";
        Assert.Contains("ParameterSeed:LoginMaxAttempts", Assert.Throws<InvalidOperationException>(bootstrap.Initialize).Message);
        cfg["ParameterSeed:LoginMaxAttempts"] = "9";
        bootstrap.Initialize();
        Assert.Equal("9", Row(ParameterSeed.Attempts).DefaultValue);
        Assert.Equal("32", Row(ParameterSeed.PageSize).DefaultValue);
    }

    [Fact]
    public void MissingOrInvalidSettingsReportOnlyTheirPaths()
    {
        var cfg = Files("appsettings.json");
        foreach (var key in new[] { "TaskSchedule:PresenceMs", "RuntimeLog:RetryMs", "Notice:TickMs" })
        {
            cfg[key] = "bad-setting";
            var ex = Assert.Throws<InvalidOperationException>(() => cfg.Number(key));
            Assert.Contains(key, ex.Message);
            Assert.DoesNotContain("bad-setting", ex.Message);
        }
        cfg["Json:TimeZone"] = "zone/unknown";
        Assert.Contains("Json:TimeZone", Assert.Throws<InvalidOperationException>(() => cfg.Zone("Json:TimeZone")).Message);
        cfg["Redis:Namespace"] = null;
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.RedisOptions(cfg));
    }

    [Fact]
    public void SplitRedisOptionsAndLegacyConnectionAreNeverMixed()
    {
        var cfg = Files("appsettings.json");
        cfg["Redis:Host"] = "127.0.0.1";
        cfg["Redis:Username"] = "local_acl";
        cfg["Redis:Password"] = "opaque,=value";
        cfg["Redis:Host"] = "cache.example.invalid";
        cfg["Redis:Port"] = "6381";
        cfg["Redis:Timeout"] = "1200ms";
        cfg["Redis:ConnectTimeout"] = "4s";
        var options = HostConfiguration.RedisOptions(cfg);
        Assert.Equal("local_acl", options.User);
        Assert.Equal("opaque,=value", options.Password);
        Assert.Contains("cache.example.invalid", Assert.Single(options.EndPoints).ToString());
        Assert.Equal(1200, options.SyncTimeout);
        Assert.Equal(1200, options.AsyncTimeout);
        Assert.Equal(4000, options.ConnectTimeout);
        cfg["Redis:Timeout"] = "0s";
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.RedisOptions(cfg));
        cfg["Redis:Connection"] = "127.0.0.1:6385,connectTimeout=900";
        options = HostConfiguration.RedisOptions(cfg);
        Assert.Equal("127.0.0.1:6385", Assert.Single(options.EndPoints).ToString());
        Assert.Equal(900, options.ConnectTimeout);
        Assert.True(string.IsNullOrEmpty(options.User));
        Assert.True(string.IsNullOrEmpty(options.Password));
    }

    [Fact]
    public void ExplicitUrlsWinAndFileRootCanBeOverridden()
    {
        var cfg = Files("appsettings.json");
        cfg["urls"] = "http://127.0.0.1:5198";
        Assert.Null(HostConfiguration.ListenUrl(cfg));
        var key = $"15/{Guid.NewGuid():N}";
        Assert.Empty(cfg["Files:Root"]!);
        cfg["Files:Root"] = "";
        var expected = Path.Combine(AppContext.BaseDirectory, "data", "files");
        Assert.Equal(Path.GetFullPath(Path.Combine(expected, key)), new LocalFileService(cfg).Resolve(15, key));
        cfg["Files:Root"] = "isolated-files";
        Assert.Equal(Path.GetFullPath("isolated-files/" + key, AppContext.BaseDirectory), new LocalFileService(cfg).Resolve(15, key));
    }

    [Theory]
    [InlineData("appsettings.json", "luxiu")]
    public void AllFiveDriverExamplesMatchTheEnvironment(string file, string database)
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, file)).Select(s => s.Trim()).ToArray();
        var examples = lines.Index().Where(x => x.Item.StartsWith("// \"Url\":")).ToArray();
        Assert.Equal(5, examples.Length);
        var drivers = new[] { "MySQL", "SQL Server", "SQLite", "Oracle", "PostgreSQL" };
        var urls = new List<string>();
        foreach (var (number, example) in examples.Index())
        {
            Assert.StartsWith($"// {number} {drivers[number]}", lines[example.Index - 1]);
            var url = JsonNode.Parse("{" + example.Item[3..].TrimEnd(',') + "}")!["Url"]!.ToString();
            Assert.DoesNotContain("User", url, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password", url, StringComparison.OrdinalIgnoreCase);
            urls.Add(url);
        }
        Assert.Single(lines, l => l.StartsWith("\"Url\":"));
        Assert.Equal(urls[0], Files(file)["DataSource:Url"]);
        Assert.Equal(database, new MySqlConnectionStringBuilder(urls[0]).Database);
        Assert.Equal(database, new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(urls[1]).InitialCatalog);
        Assert.Equal($"data/{database}.db", new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(urls[2]).DataSource);
        Assert.EndsWith("/" + database, new Oracle.ManagedDataAccess.Client.OracleConnectionStringBuilder(urls[3]).DataSource);
        Assert.Equal(database, new Npgsql.NpgsqlConnectionStringBuilder(urls[4]).Database);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Testing", false)]
    [InlineData("Production", false)]
    public void EnvironmentFilesAndCommandLineUseTheHostOrder(string environment, bool enabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment, ContentRootPath = AppContext.BaseDirectory,
            Args = ["--Redis:Port=6381", $"--Codegen:Enabled={enabled}",
                "--DataSource:Url=Data Source=:memory:", "--DataSource:DbType=2", "--Redis:InMemory=true"]
        });
        using var cfg = builder.Configuration;
        var sources = ((IConfigurationRoot)cfg).Providers
            .OfType<Microsoft.Extensions.Configuration.Json.JsonConfigurationProvider>()
            .Select(provider => provider.Source.Path)
            .Where(path => path?.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase) == true);
        Assert.Equal(new[] { "appsettings.json", $"appsettings.{environment}.json" }, sources);
        HostConfiguration.ValidateEnvironmentTargets(cfg, environment);
        Assert.Equal(6381, cfg.GetValue<int>("Redis:Port"));
        Assert.Equal(enabled, DevtoolsService.Enabled(cfg, environment));
        cfg["Codegen:Enabled"] = "true";
        Assert.Equal(environment != "Production", DevtoolsService.Enabled(cfg, environment));
        cfg["Codegen:Enabled"] = "false";
        Assert.False(DevtoolsService.Enabled(cfg, environment));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void MissingEnvironmentTargetsCannotFallBackToProduction(string environment)
    {
        var builder = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json");
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.ValidateEnvironmentTargets(builder.Build(), environment));
        builder.AddCommandLine(["--DataSource:Url=Server=127.0.0.1;Database=isolated;"]);
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.ValidateEnvironmentTargets(builder.Build(), environment));
        builder.AddCommandLine(["--Redis:Namespace=isolated"]);
        var cfg = builder.Build();
        HostConfiguration.ValidateEnvironmentTargets(cfg, environment);
        var port = environment == "Development" ? 5180 : 8180;
        Assert.Equal($"http://127.0.0.1:{port}", HostConfiguration.ListenUrl(cfg, environment));
        builder.AddCommandLine(["--Server:Port=55182"]);
        Assert.Equal("http://127.0.0.1:55182", HostConfiguration.ListenUrl(builder.Build(), environment));
    }

    [Fact]
    public void PortFallbackAndExplicitOverridesAreIndependent()
    {
        using var empty = new ConfigurationManager();
        Assert.Throws<InvalidOperationException>(() => HostConfiguration.ListenUrl(empty));
        Assert.Throws<InvalidOperationException>(() => InfrastructureRegistration.ResolveWorkerId(empty));
        var cfg = Files("appsettings.json");
        Assert.Equal("http://127.0.0.1:5180", HostConfiguration.ListenUrl(cfg, "Development"));
        Assert.Equal("http://127.0.0.1:8180", HostConfiguration.ListenUrl(cfg, "Testing"));
        Assert.Equal("http://127.0.0.1:9180", HostConfiguration.ListenUrl(cfg, "Production"));
        cfg["Server:Port"] = "55181";
        Assert.Equal("http://127.0.0.1:55181", HostConfiguration.ListenUrl(cfg));
        cfg["http_ports"] = "5100";
        Assert.Null(HostConfiguration.ListenUrl(cfg));
        cfg["Cors:Origins:0"] = "https://legacy.invalid";
        cfg["Web:Origins"] = "https://other.invalid";
        Assert.Equal("https://legacy.invalid", Assert.Single(HostConfiguration.Origins(cfg)));
        Assert.Equal(1000L * 1024 * 1024, HostConfiguration.Bytes(Files("appsettings.json"), "Multipart:MaxFileSize"));
    }

    [Fact]
    public async Task CaptureWritesOneLocalMessageWithoutSmtp()
    {
        var folder = Directory.CreateTempSubdirectory("lx-mail-");
        try
        {
            using var host = new Host();
            Host.SetParameter(host.Services, "web.public_origin", "http://127.0.0.1:5174");
            Host.SetParameter(host.Services, "mail.capture_folder", folder.FullName);
            Host.SetParameter(host.Services, "mail.host", "unreachable.invalid");
            using var scope = host.Services.CreateScope();
            var sender = ActivatorUtilities.CreateInstance<SmtpEmailChannelService>(scope.ServiceProvider);
            Assert.True(await sender.SendAsync(new NotificationRule(), new User { Email = "someone@example.invalid" },
                "Announcement", "/notices", default));
            using var message = MimeKit.MimeMessage.Load(Assert.Single(folder.GetFiles("*.eml")).FullName);
            Assert.Contains("http://127.0.0.1:5174/notices", message.TextBody);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task CaptchaWindowAndRuntimeReplayUseIsolatedResources()
    {
        using var host = new Host { UseDefaultCaptcha = true };
        using var server = host.WithWebHostBuilder(b => b.UseSetting("RuntimeLog:RetryMs", "600000"));
        Host.SetParameter(server.Services, "captcha.issue_limit", "1");
        using var http = server.CreateClient();
        using var first = await http.GetAsync("/api/v1/auth/captcha");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await http.GetAsync("/api/v1/auth/captcha");
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.True(second.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("1", second.Headers.GetValues("RateLimit-Limit").Single());
        Assert.Equal("0", second.Headers.GetValues("RateLimit-Remaining").Single());
        Assert.True(int.Parse(second.Headers.GetValues("RateLimit-Reset").Single()) >= 1);
        Assert.Equal(ErrorCodes.TooManyRequests, (await second.Content.ReadFromJsonAsync<JsonNode>())!["code"]!.ToString());
        var log = new AuditLog { TenantId = Store.System, Id = Yitter.IdGenerator.YitIdHelper.NextId(), LogType = "RUNTIME",
            CreatedAt = DateTime.UtcNow, TraceId = Guid.NewGuid().ToString("N"), StatusCode = 500 };
        var spool = server.Services.GetRequiredService<RuntimeLogSpool>();
        spool.Enqueue(log);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(host.Root, "runtime-logs"), "*.pending"));
        Assert.DoesNotContain(log.TraceId, File.ReadAllText(file));
        spool.Replay(default);
        spool.Enqueue(log);
        spool.Replay(default);
        Assert.False(File.Exists(file));
        using var scope = server.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<Database>().Main;
        Assert.Equal(1, store.Rows<AuditLog>().Count(a => a.Id == log.Id));
    }

    [Fact]
    public void ReadOnlyStartupChecksStructureWithoutWrites()
    {
        using var host = new Host();
        using var scope = host.Services.CreateScope();
        var provider = scope.ServiceProvider;
        var config = provider.GetRequiredService<IConfiguration>();
        var db = provider.GetRequiredService<Database>().Main;
        var bootstrap = provider.GetRequiredService<Bootstrap>();
        var count = db.Db.DbMaintenance.GetTableInfoList(false).Count;
        config["Database:Initialization:AutoUpgrade"] = "false";
        var writes = new List<string>();
        db.Db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(sql, @"(?i)^\s*(update|delete|insert|create|alter|drop)\b"))
                writes.Add(sql.Split(' ')[0]);
        };
        bootstrap.Initialize();
        Assert.Empty(writes);
        Assert.Equal(count, db.Db.DbMaintenance.GetTableInfoList(false).Count);
        db.Db.Ado.ExecuteCommand("ALTER TABLE sys_audit_log DROP COLUMN duration_ms");
        Assert.Equal(ErrorCodes.MigrationConflict, Assert.Throws<Fault>(bootstrap.Initialize).Code);
        config["Database:StartupCheck:CheckTableStructure"] = "false";
        bootstrap.Initialize();
    }


    [Fact]
    public async Task FirstRunCanCreateAnIsolatedDatabaseAndUsesUtc()
    {
        using var host = new Host { CreateMainOnStartup = true };
        using var http = host.CreateClient();
        var health = await http.GetFromJsonAsync<JsonNode>("/health");
        Assert.Equal("Healthy", health!["status"]!.ToString());
        Assert.Equal(TimeSpan.Zero, DateTimeOffset.Parse(health["checkedAt"]!.ToString()).Offset);
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        if (host.UseMySql)
        {
            Assert.Equal("+00:00", main.Db.Ado.GetString("SELECT @@session.time_zone"));
            Assert.Equal("+00:00", main.Db.Ado.GetString("SELECT @@session.time_zone"));
        }
        Assert.True(main.Db.DbMaintenance.IsAnyTable("sys_user", false));
    }


    [Fact]
    public void ProductionUsesPublicPortUnlessExplicitlyOverridden()
    {
        const string expected = "http://127.0.0.1:9180";
        var cfg = Files("appsettings.json");
        Assert.Equal(expected, HostConfiguration.ListenUrl(cfg, "Production"));
        cfg["Server:Port"] = "19180";
        Assert.Equal("http://127.0.0.1:19180", HostConfiguration.ListenUrl(cfg, "Production"));
        foreach (var key in new[] { "urls", "http_ports", "https_ports" })
        {
            cfg[key] = key == "urls" ? "https://127.0.0.1:19280" : "19280";
            Assert.Null(HostConfiguration.ListenUrl(cfg, "Production"));
            cfg[key] = null;
        }
    }

    [Theory]
    [InlineData("", "https://portal.example.com:5175", false)]
    [InlineData("https://portal.example.com:5175", "https://portal.example.com:5175", true)]
    [InlineData("https://portal.example.com:5175", "https://portal.example.com:5173", false)]
    [InlineData("https://portal.example.com:5175", "https://other.example.com:5175", false)]
    public async Task ProductionCorsRequiresAnExactConfiguredOrigin(string allow, string origin, bool accepted)
    {
        var cfg = Files("appsettings.json");
        Assert.Empty(HostConfiguration.Origins(cfg));
        if (allow.Length != 0) cfg["Web:Origins"] = allow;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Production", ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddWebApi(cfg);
        await using var app = builder.Build();
        app.UseRouting();
        app.UseCors();
        app.MapGet("/probe", () => "ok");
        await app.StartAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/probe");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(accepted, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        if (accepted) Assert.Equal(origin, Assert.Single(values!));
    }

}
