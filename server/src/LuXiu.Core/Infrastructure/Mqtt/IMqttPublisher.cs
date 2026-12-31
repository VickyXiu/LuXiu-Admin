namespace LuXiu.Core;

/// <summary>应用共享的 MQTT 发布入口。</summary>
public interface IMqttPublisher
{
    /// <summary>连接及订阅已就绪。</summary>
    bool IsConnected { get; }

    /// <summary>按 QoS 1 发布。未启用、尚未连接或 Broker 拒绝时返回 false，不在内存积压消息。</summary>
    Task<bool> PublishAsync(string topic, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default);
}
