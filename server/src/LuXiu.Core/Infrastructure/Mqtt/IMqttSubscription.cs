namespace LuXiu.Core;

/// <summary>以单例注册的订阅回调。需要数据库等作用域依赖时，在回调内创建作用域。</summary>
public interface IMqttSubscription
{
    /// <summary>订阅过滤器，支持 MQTT 单层和多层通配符。</summary>
    string TopicFilter { get; }

    /// <summary>处理匹配消息。QoS 1 可能重复投递，订阅方应保证业务幂等。</summary>
    Task HandleAsync(string topic, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken);
}
