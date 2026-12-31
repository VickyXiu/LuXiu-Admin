using LuXiu.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MQTTnet;
using Xunit;

public sealed class OptionalIntegrationTests
{
    private static IConfiguration Config(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(x => x.Key, x => (string?)x.Value)).Build();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledIntegrationsDoNotConstructClientsOrRegisterBackgroundConnections(bool includeSettings)
    {
        var cfg = includeSettings
            ? Config(("Ai:Enabled", "false"), ("Mqtt:Enabled", "false"), ("Mqtt:Port", "not-used"))
            : Config();
        var services = new ServiceCollection();
        services.AddAiGateway(cfg, _ => throw new InvalidOperationException("The disabled factory ran."));
        services.AddMqttMessaging(cfg);
        await using var root = services.BuildServiceProvider(validateScopes: true);
        await using var scope = root.CreateAsyncScope();
        var ai = scope.ServiceProvider.GetRequiredService<IAiGatewayService>();
        Assert.False(ai.IsAvailable);
        Assert.Null(await ai.GetResponseAsync([new ChatMessage(ChatRole.User, "离线")]));
        Assert.Null(root.GetService<IChatClient>());
        Assert.Empty(root.GetServices<IHostedService>());
        Assert.Null(root.GetService<MqttClientOptions>());
        var mqtt = root.GetRequiredService<IMqttPublisher>();
        Assert.False(mqtt.IsConnected);
        Assert.False(await mqtt.PublishAsync("station/reading", new byte[] { 1 }));
    }

    [Fact]
    public async Task AiForwardsMessagesOptionsAndCancellationOnlyWhenAProviderIsRegistered()
    {
        var cfg = Config(("Ai:Enabled", "true"));
        var empty = new ServiceCollection().AddAiGateway(cfg);
        using var missing = empty.BuildServiceProvider();
        Assert.False(missing.GetRequiredService<IAiGatewayService>().IsAvailable);

        var services = new ServiceCollection().AddAiGateway(cfg, _ => new LocalChatClient());
        using var root = services.BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();
        var gateway = scope.ServiceProvider.GetRequiredService<IAiGatewayService>();
        Assert.True(gateway.IsAvailable);
        var messages = new[] { new ChatMessage(ChatRole.User, "天气") };
        var reply = await gateway.GetResponseAsync(messages, new ChatOptions { ModelId = "local" });
        Assert.Equal("local/天气", reply!.Text);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => gateway.GetResponseAsync(messages,
            cancellationToken: new CancellationToken(true)));
    }

    private sealed class LocalChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $"{options?.ModelId}/{messages.Single().Text}")));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public void MqttValidatesEnabledConfigurationBeforeConnecting()
    {
        foreach (var bad in new[] { Config(("Mqtt:Enabled", "true")),
                     Config(("Mqtt:Enabled", "true"), ("Mqtt:Host", "localhost"), ("Mqtt:Port", "65536")) })
            Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddMqttMessaging(bad));

        var cfg = Config(("Mqtt:Enabled", "true"), ("Mqtt:Host", "localhost"), ("Mqtt:Port", "8883"),
            ("Mqtt:ClientId", "station"), ("Mqtt:UseTls", "true"));
        var services = new ServiceCollection().AddLogging().AddMqttMessaging(cfg);
        using var root = services.BuildServiceProvider(validateScopes: true);
        var options = root.GetRequiredService<MqttClientOptions>();
        Assert.Equal("station", options.ClientId);
        var tcp = Assert.IsType<MqttClientTcpOptions>(options.ChannelOptions);
        Assert.True(tcp.TlsOptions.UseTls);
        Assert.False(tcp.TlsOptions.AllowUntrustedCertificates);
        Assert.False(root.GetRequiredService<IMqttPublisher>().IsConnected);
        Assert.Single(root.GetServices<IHostedService>());
    }
}

public partial class ApiTests
{
    [Fact]
    public void OptionalClientsAreDormantInTheDefaultWebHost()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var cfg = services.GetRequiredService<IConfiguration>();
        Assert.False(cfg.Switch("Ai:Enabled"));
        Assert.False(cfg.Switch("Mqtt:Enabled"));
        Assert.False(services.GetRequiredService<IAiGatewayService>().IsAvailable);
        Assert.False(services.GetRequiredService<IMqttPublisher>().IsConnected);
        Assert.DoesNotContain(services.GetServices<IHostedService>(), service => service is MqttConnectionService);
    }
}
