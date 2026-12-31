using MQTTnet;

namespace LuXiu.Core;

/// <summary>可选 MQTT 客户端注册。关闭时不启动后台任务或创建连接。</summary>
public static class MqttRegistration
{
    /// <summary>配置 Broker 和传输层，订阅通过 IMqttSubscription 注册。</summary>
    public static IServiceCollection AddMqttMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<MqttPublisherService>();
        services.AddSingleton<IMqttPublisher>(sp => sp.GetRequiredService<MqttPublisherService>());
        var cfg = configuration.GetSection("Mqtt");
        if (cfg["Enabled"] == null || !cfg.Switch("Enabled")) return services;

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(cfg.RequiredText("Host"), cfg.Number("Port", 1, 65535))
            .WithCleanStart()
            .WithTimeout(TimeSpan.FromSeconds(10));
        if (cfg["UseTls"] == null || cfg.Switch("UseTls")) builder.WithTlsOptions(tls => tls.UseTls());
        if (!string.IsNullOrWhiteSpace(cfg["ClientId"])) builder.WithClientId(cfg.RequiredText("ClientId"));
        if (!string.IsNullOrWhiteSpace(cfg["Username"]) || !string.IsNullOrEmpty(cfg["Password"]))
            builder.WithCredentials(cfg.RequiredText("Username"), cfg["Password"]);
        services.AddSingleton(builder.Build());
        return services.AddHostedService<MqttConnectionService>();
    }
}
