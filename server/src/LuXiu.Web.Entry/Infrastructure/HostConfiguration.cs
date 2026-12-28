using Microsoft.Extensions.Configuration.Json;
using StackExchange.Redis;

/// <summary>校验环境隔离并解析监听地址和 Redis 单实例配置。</summary>
public static class HostConfiguration
{
    private static bool IsNonProductionTarget(string? environment) =>
        string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(environment, "Testing", StringComparison.OrdinalIgnoreCase);

    // 按实际加载顺序识别环境文件及显式覆盖，不以文件是否存在或值是否等于默认值推断来源。
    private static bool IsExplicit(IConfigurationRoot cfg, string key)
    {
        foreach (var provider in cfg.Providers.Reverse())
        {
            if (provider is JsonConfigurationProvider { Source.Path: "appsettings.json" }) break;
            if (provider.TryGet(key, out var value)) return !string.IsNullOrWhiteSpace(value);
        }
        return false;
    }

    /// <summary>开发和测试必须明确选择主库及缓存，防止缺少环境配置时继承生产目标。</summary>
    public static void ValidateEnvironmentTargets(IConfigurationRoot cfg, string environment)
    {
        if (!IsNonProductionTarget(environment)) return;
        var sqlite = cfg.Number("DataSource:DbType", 0, 4) == 2 && string.IsNullOrWhiteSpace(cfg["DataSource:Url"]);
        if ((!IsExplicit(cfg, "DataSource:Url") && !IsExplicit(cfg, "ConnectionStrings:Main") && !sqlite) ||
            (!cfg.Switch("Redis:InMemory") && !IsExplicit(cfg, "Redis:Namespace")))
            throw new InvalidOperationException($"Missing {environment} database or Redis target. " +
                $"Check appsettings.{environment}.json in the content root or supply explicit environment overrides.");
    }

    /// <summary>显式 URLs 或宿主端口优先，否则组合当前环境的 HTTP 监听地址。</summary>
    public static string? ListenUrl(IConfiguration cfg, string? environmentName = null)
    {
        if (!string.IsNullOrWhiteSpace(cfg["urls"]) || !string.IsNullOrWhiteSpace(cfg["http_ports"]) ||
            !string.IsNullOrWhiteSpace(cfg["https_ports"])) return null;
        var address = cfg.RequiredText("Server:Address");
        var key = IsNonProductionTarget(environmentName) && cfg is IConfigurationRoot root && !IsExplicit(root, "Server:Port")
            ? (string.Equals(environmentName, "Testing", StringComparison.OrdinalIgnoreCase)
                ? "Server:TestingPort" : "Server:DevelopmentPort")
            : "Server:Port";
        var port = cfg.Number(key, max: 65535);
        return new UriBuilder("http", address, port).Uri.GetLeftPart(UriPartial.Authority);
    }

    /// <summary>业务与实时通信使用相同的 Redis 节点、凭据和超时。旧完整连接串独立解析。</summary>
    public static ConfigurationOptions RedisOptions(IConfiguration cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg["Redis:Namespace"]))
            throw new InvalidOperationException("Redis__Namespace is required.");
        var legacy = cfg["Redis:Connection"];
        if (!string.IsNullOrWhiteSpace(legacy)) return ConfigurationOptions.Parse(legacy);

        var host = cfg["Redis:Host"]?.Trim();
        if (string.IsNullOrEmpty(host)) throw new InvalidOperationException("Redis__Host is required.");
        int timeout = Milliseconds(cfg, "Redis:Timeout");
        var options = new ConfigurationOptions
        {
            ConnectTimeout = Milliseconds(cfg, "Redis:ConnectTimeout"),
            SyncTimeout = timeout, AsyncTimeout = timeout
        };
        options.EndPoints.Add(host, cfg.Number("Redis:Port", max: 65535));
        if (!string.IsNullOrWhiteSpace(cfg["Redis:Username"])) options.User = cfg["Redis:Username"];
        if (!string.IsNullOrEmpty(cfg["Redis:Password"])) options.Password = cfg["Redis:Password"];
        return options;
    }

    private static int Milliseconds(IConfiguration cfg, string key)
    {
        var value = cfg.RequiredText(key).ToLowerInvariant();
        var suffix = value.EndsWith("ms", StringComparison.Ordinal) ? "ms" : "s";
        var factor = suffix == "ms" ? 1 : 1000;
        if (!value.EndsWith(suffix, StringComparison.Ordinal) ||
            !int.TryParse(value[..^suffix.Length], out int amount) || amount < 1 || amount > int.MaxValue / factor)
            throw new InvalidOperationException($"{key} must be a positive duration in s or ms.");
        return amount * factor;
    }

    /// <summary>启动前提示可能影响环境隔离的兼容配置，不输出凭据或连接串。</summary>
    public static void WarnAboutOverrides(this WebApplication app)
    {
        var cfg = app.Configuration;
        if (!string.IsNullOrWhiteSpace(cfg.GetConnectionString("Main")))
            app.Logger.LogWarning("ConnectionStrings__Main overrides all DataSource settings.");
        if (!string.IsNullOrWhiteSpace(cfg["Redis:Connection"]))
            app.Logger.LogWarning("Redis__Connection overrides split Redis connection settings. Namespace is separate.");
        if (cfg.GetSection("Cors:Origins").GetChildren().Any())
            app.Logger.LogWarning("Legacy Cors__Origins overrides Web__Origins.");
        if (cfg["Snowflake:WorkerId"] is not null)
            app.Logger.LogWarning("Migrate Snowflake__WorkerId to SnowId__WorkerId. Effective worker ID: {WorkerId}",
                app.Services.GetRequiredService<SnowIdSettings>().WorkerId);
    }

    /// <summary>旧跨域数组优先，否则按逗号拆分前端来源。</summary>
    public static string[] Origins(IConfiguration cfg) =>
        cfg.GetSection("Cors:Origins").Get<string[]>() ??
        (cfg["Web:Origins"] ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>上传限制可写为 MB 或字节数。</summary>
    public static long Bytes(IConfiguration cfg, string key)
    {
        var text = cfg.RequiredText(key);
        var mb = text.EndsWith("MB", StringComparison.OrdinalIgnoreCase);
        if (!long.TryParse(mb ? text[..^2] : text, out var n) || n <= 0) throw new InvalidOperationException(key);
        if (mb && n > long.MaxValue / (1024 * 1024)) throw new InvalidOperationException(key);
        return mb ? n * 1024 * 1024 : n;
    }
}
