using Serilog;
using Serilog.Formatting.Compact;

/// <summary>宿主管理日志生命周期，Serilog 按类别过滤。</summary>
public static class StructuredLogging
{
    /// <summary>控制台与本地滚动日志。集成测试沿用测试宿主的日志提供程序。</summary>
    public static void AddStructuredLogging(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsEnvironment("Testing"))
        {
            builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
            builder.Logging.AddFilter("ZiggyCreatures.Caching.Fusion", LogLevel.Warning);
            return;
        }
        builder.Services.AddSerilog((services, logger) =>
        {
            var config = services.GetRequiredService<IConfiguration>();
            logger.ReadFrom.Configuration(config)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                // 请求起始日志可能包含实时连接令牌。
                .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", Serilog.Events.LogEventLevel.Warning)
                // 避免逐请求记录内部缓存键。
                .MinimumLevel.Override("ZiggyCreatures.Caching.Fusion", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .WriteTo.File(new CompactJsonFormatter(), Path.Combine(StoragePaths.Root(config), "logs", "host-.json"),
                    rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true,
                    fileSizeLimitBytes: HostConfiguration.Bytes(config, "Serilog:FileSizeLimit"),
                    retainedFileCountLimit: null,
                    retainedFileTimeLimit: TimeSpan.FromDays(config.Number("Serilog:RetentionDays", 1, 365)));
        });
    }
}
