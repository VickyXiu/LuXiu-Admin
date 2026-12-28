using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>领域事件通道与订阅注册。</summary>
public static class EventRegistration
{
    /// <summary>使用与会话相同的后端，测试环境通过排空钩子代替定时轮询。</summary>
    public static void AddDomainEvents(this IServiceCollection services, bool memory, bool testing)
    {
        if (memory) services.AddSingleton<IEventQueue, MemoryEventQueue>();
        else services.AddSingleton<IEventQueue, RedisEventQueue>();
        services.AddSingleton<RetryEventHandlerExecutor>();
        services.AddSingleton(sp => new EventPump(sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<RetryEventHandlerExecutor>(), sp.GetRequiredService<IEventQueue>(),
            sp.GetRequiredService<ILogger<EventPump>>()));
        if (!testing) services.AddHostedService(sp => sp.GetRequiredService<EventPump>());
        services.AddScoped<IEventPublisher, EventPublisher>();
        services.Subscribe<CacheInvalidated, CacheInvalidationHandler>();
    }

    /// <summary>注册业务程序集内的领域事件与处理器。</summary>
    public static void Subscribe<T, THandler>(this IServiceCollection services)
        where T : IDomainEvent where THandler : class, IEventHandler<T>
    {
        services.AddScoped<ISubscription, Subscription<T>>();
        services.AddScoped<IEventHandler<T>, THandler>();
    }
}
