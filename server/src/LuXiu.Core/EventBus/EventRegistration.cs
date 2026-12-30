using DotNetCore.CAP;
using DotNetCore.CAP.Filter;
using DotNetCore.CAP.Internal;
using DotNetCore.CAP.Messages;
using DotNetCore.CAP.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Savorboard.CAP.InMemoryMessageQueue;
using StackExchange.Redis;

namespace LuXiu.Core;

/// <summary>事务消息存储、消费确认与订阅注册。</summary>
public static class EventRegistration
{
    /// <summary>CAP 使用各业务库原生存储，Redis Streams 和单机离线传输共用同一套订阅。</summary>
    public static void AddDomainEvents(this IServiceCollection services, IConfiguration cfg, ConfigurationOptions? redis)
    {
        var prefix = cfg.RequiredText("Redis:Namespace") + ":cap";
        services.AddSingleton<ISnowflakeId, MessageIds>();
        services.AddSingleton<EventPump>();
        services.AddSingleton<CapDatabases>();
        services.AddSingleton(new CapStorageMarkerService("LuXiu"));
        services.AddSingleton<IStorageInitializer>(sp => sp.GetRequiredService<CapDatabases>());
        services.AddSingleton<IDataStorage, CapStorage>();
        services.AddCap(options =>
        {
            if (redis == null) options.UseInMemoryMessageQueue();
            else options.UseRedis(o => o.Configuration = redis.Clone());
            options.TopicNamePrefix = prefix;
            options.DefaultGroupName = prefix + ":workers";
            options.EnableSubscriberParallelExecute = true;
            options.SubscriberParallelExecuteThreadCount = 8;
            options.FailedRetryCount = 4;
            options.FailedThresholdCallback = info => info.ServiceProvider.GetRequiredService<ILogger<EventPump>>()
                .LogError("CAP {Action} failed after all attempts for message {MessageId}", info.MessageType, info.Message.GetId());
        }).AddSubscribeFilter<RetrySpacing>();
        services.AddScoped<IEventPublisher, EventPublisher>();
        services.AddScoped<DomainSubscriber>();
        services.Subscribe<CacheInvalidated, CacheInvalidationHandler>();
    }

    /// <summary>注册业务程序集内的领域事件与处理器。</summary>
    public static void Subscribe<T, THandler>(this IServiceCollection services)
        where T : IDomainEvent where THandler : class, IEventHandler<T>
    {
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISubscription, Subscription<T>>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IEventHandler<T>, THandler>());
    }

    /// <summary>为有独立业务投递记录的外部调用注册异步处理器。</summary>
    public static void SubscribeDelivery<T, THandler>(this IServiceCollection services)
        where T : IExternalDelivery where THandler : class, IExternalDeliveryHandler<T>
    {
        services.AddScoped<ISubscription, ExternalSubscription<T>>();
        services.AddScoped<IExternalDeliveryHandler<T>, THandler>();
    }

    private sealed class MessageIds : ISnowflakeId
    {
        public long NextId() => Yitter.IdGenerator.YitIdHelper.NextId();
    }

    // CAP 管理尝试次数、延迟补偿与最终状态。仅为紧邻的重试增加带抖动的退避。
    private sealed class RetrySpacing(IHostApplicationLifetime lifetime) : SubscribeFilter
    {
        public override Task OnSubscribeExecutingAsync(ExecutingContext context)
        {
            var retries = context.MediumMessage.Retries;
            if (retries == 0) return Task.CompletedTask;
            var floor = 100 << Math.Min(retries - 1, 5);
            return Task.Delay(Random.Shared.Next(floor, floor * 2), lifetime.ApplicationStopping);
        }
    }
}
