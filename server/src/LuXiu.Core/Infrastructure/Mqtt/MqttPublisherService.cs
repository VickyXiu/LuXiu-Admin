using System.Buffers;
using MQTTnet;
using MQTTnet.Protocol;

namespace LuXiu.Core;

/// <summary>仅在连接和订阅就绪后发布消息，连接生命周期由托管服务负责。</summary>
internal sealed class MqttPublisherService : IMqttPublisher
{
    internal volatile IMqttClient? Client;

    public bool IsConnected => Client?.IsConnected == true;

    public async Task<bool> PublishAsync(string topic, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        if (Client is not { IsConnected: true } client) return false;
        var message = new MqttApplicationMessageBuilder().WithTopic(topic)
            .WithPayload(new ReadOnlySequence<byte>(payload))
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build();
        return (await client.PublishAsync(message, cancellationToken)).IsSuccess;
    }
}
