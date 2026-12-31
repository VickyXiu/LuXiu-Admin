using Microsoft.Extensions.AI;

namespace LuXiu.Core;

/// <summary>模型适配器由宿主提供。关闭时不创建客户端，也不解析提供方依赖。</summary>
internal sealed class AiGatewayService(IChatClient? client) : IAiGatewayService
{
    public bool IsAvailable => client != null;

    public async Task<ChatResponse?> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        client == null ? null : await client.GetResponseAsync(messages, options, cancellationToken);
}

/// <summary>可选的 Microsoft.Extensions.AI 对话客户端注册入口。</summary>
public static class AiRegistration
{
    /// <summary>可传入客户端工厂，也可由宿主单独注册 IChatClient。</summary>
    public static IServiceCollection AddAiGateway(this IServiceCollection services, IConfiguration configuration,
        Func<IServiceProvider, IChatClient>? factory = null)
    {
        var enabled = configuration["Ai:Enabled"] != null && configuration.Switch("Ai:Enabled");
        if (enabled && factory != null) services.AddChatClient(factory);
        return services.AddScoped<IAiGatewayService>(sp =>
            new AiGatewayService(enabled ? sp.GetService<IChatClient>() : null));
    }
}
