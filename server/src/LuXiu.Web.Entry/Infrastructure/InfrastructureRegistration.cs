using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.DataProtection;
using StackExchange.Redis;
using ZiggyCreatures.Caching.Fusion;

/// <summary>宿主基础设施注册。</summary>
public static class InfrastructureRegistration
{
    /// <summary>注册数据库、认证和会话依赖。</summary>
    public static void AddInfrastructure(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var cfg = builder.Configuration;
        services.AddAiGateway(cfg);
        services.AddMqttMessaging(cfg);
        var dev = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
        var snowId = SnowIdSettings.Read(cfg);
        snowId.InitializeGenerator();
        services.AddSingleton(snowId);
        services.AddSingleton<SnowIdLease>();
        services.AddHostedService(sp => sp.GetRequiredService<SnowIdLease>());
        var keys = Directory.CreateDirectory(Path.Combine(StoragePaths.Root(cfg), "keys"));
        services.AddDataProtection().SetApplicationName("LuXiu").PersistKeysToFileSystem(keys);
        var signing = cfg["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(signing)) signing = null;
        if (signing is not { Length: >= 32 } && !dev) throw new InvalidOperationException("Jwt__Secret must contain at least 32 characters.");
        var key = new SymmetricSecurityKey(signing is { Length: >= 32 } ? System.Text.Encoding.UTF8.GetBytes(signing)
            : System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        services.AddSingleton(key);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/hubs/realtime") &&
                        context.Request.Query["access_token"] is { Count: 1 } token)
                        context.Token = token[0];
                    return Task.CompletedTask;
                }
            };
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = "LuXiu", ValidAudience = "LuXiu.Web", IssuerSigningKey = key,
                ValidateIssuerSigningKey = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
            };
        });
        var memory = dev && cfg.Switch("Redis:InMemory");
        services.AddAuthorization();
        services.AddHybridCache();
        services.AddSingleton<BusinessCache>();
        var cache = services.AddFusionCache()
            .WithOptions(o =>
            {
                o.DistributedCacheKeyModifierMode = CacheKeyModifierMode.None;
                o.BackplaneChannelPrefix = cfg.RequiredText("Redis:Namespace") + ":fusion";
                o.EnableSyncEventHandlersExecution = true;
                o.DisableTagging = true;
            })
            .WithDefaultEntryOptions(o =>
            {
                o.AllowBackgroundDistributedCacheOperations = false;
                o.AllowBackgroundBackplaneOperations = false;
                o.IsFailSafeEnabled = false;
            });
        var hub = services.AddSignalR();
        if (!memory)
        {
            var redis = HostConfiguration.RedisOptions(cfg);
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
            services.AddStackExchangeRedisCache(o => o.ConfigurationOptions = redis.Clone());
            cache.WithSystemTextJsonSerializer(new System.Text.Json.JsonSerializerOptions { IncludeFields = true })
                .WithRegisteredDistributedCache()
                .WithStackExchangeRedisBackplane(o => o.ConfigurationOptions = redis.Clone());
            // Redis 3 将 INFO 归为管理命令。统计连接只开放握手和只读统计，业务连接不放开管理权限。
            services.AddKeyedSingleton<IConnectionMultiplexer>("redis-stats", (_, _) =>
            {
                var stats = redis.Clone();
                stats.AllowAdmin = true;
                stats.CommandMap = CommandMap.Create(new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    { "AUTH", "HELLO", "CLIENT", "PING", "ECHO", "SELECT", "INFO" }, available: true);
                return ConnectionMultiplexer.Connect(stats);
            });
            hub.AddStackExchangeRedis(options =>
            {
                options.Configuration = redis.Clone();
                options.Configuration.ChannelPrefix = RedisChannel.Literal(cfg.RequiredText("Redis:Namespace") + ":signalr:");
            });
        }
        services.AddSingleton<IRealtime, Realtime>();
        services.AddScoped<IHostJobs>(p => ActivatorUtilities.CreateInstance<NotificationWorker>(p));
        foreach (var setting in new[] { "Tenants:TickMs", "Notice:TickMs", "Files:CleanupIntervalMs",
            "Redis:DictionaryCacheSeconds", "Localization:CacheSeconds", "Notifications:ChannelTimeoutMs",
            "Notifications:RealtimeTimeoutMs", "Notifications:DeferredCheckMinutes", "RuntimeLog:RetryMs",
            "RuntimeLog:ReplayBatchSize", "Operations:Health:DatabaseTimeoutMs",
            "Operations:Health:RedisTimeoutMs" })
            _ = cfg.Number(setting);
        _ = cfg.Number("Operations:Health:ResultCacheMs", 0);
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheckService>("database", HealthStatus.Degraded,
                timeout: TimeSpan.FromMilliseconds(cfg.Number("Operations:Health:DatabaseTimeoutMs")))
            .AddCheck<RedisHealthCheckService>("redis", HealthStatus.Degraded,
                timeout: TimeSpan.FromMilliseconds(cfg.Number("Operations:Health:RedisTimeoutMs")));
        services.AddSingleton<RuntimeLogSpool>();
        services.AddSingleton<RequestLimits>();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy<string, CaptchaIssueService>("captcha");
        });
        services.AddScoped<SignatureAuthService>();
        services.AddScoped<OpenExecutionService>();
        services.AddDomainEvents(cfg, memory ? null : HostConfiguration.RedisOptions(cfg));
        if (memory)
        {
            services.AddSingleton<IDistributedLock, MemoryDistributedLock>();
            services.AddSingleton<ISessions, MemorySessions>();
            services.AddSingleton<IDictionaryRevision, MemoryRevision>();
        }
        else
        {
            services.AddSingleton<RedisDistributedLock>();
            services.AddSingleton<IDistributedLock>(sp => sp.GetRequiredService<RedisDistributedLock>());
            services.AddSingleton<ISessions, RedisSessions>();
            services.AddSingleton<IDictionaryRevision, RedisRevision>();
        }
    }

    /// <summary>按配置源优先级解析节点号，兼容配置文件、环境变量及命令行中的旧键。</summary>
    public static int ResolveWorkerId(IConfigurationRoot configuration)
    {
        var max = (1 << configuration.Number("SnowId:WorkerIdBitLength", 1, 15)) - 1;
        // 新文件含默认节点号，直接读取新键再回退会遮蔽高优先级的旧键。
        foreach (var provider in configuration.Providers.Reverse())
        {
            var current = provider.TryGet("SnowId:WorkerId", out var value);
            var legacy = provider.TryGet("Snowflake:WorkerId", out var old);
            if (!current && !legacy) continue;
            if (current && legacy && value != old)
                throw new InvalidOperationException("Conflicting worker IDs. Keep only SnowId__WorkerId.");
            if (!int.TryParse(current ? value : old, out var worker) || worker < 0 || worker > max)
                throw new InvalidOperationException($"SnowId__WorkerId must be between 0 and {max}.");
            return worker;
        }
        throw new InvalidOperationException("Missing SnowId__WorkerId.");
    }
}
