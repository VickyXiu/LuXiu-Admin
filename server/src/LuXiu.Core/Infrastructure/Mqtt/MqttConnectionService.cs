using System.Buffers;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Protocol;

namespace LuXiu.Core;

/// <summary>连接外部 Broker。每次重连重新订阅，停机取消连接和回调，不在本机监听端口。</summary>
internal sealed class MqttConnectionService(MqttClientOptions options, MqttPublisherService publisher,
    IEnumerable<IMqttSubscription> subscriptions, ILogger<MqttConnectionService> logger) : BackgroundService
{
    private readonly IMqttSubscription[] handlers = subscriptions.ToArray();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var filters = handlers.Select(x => x.TopicFilter).Distinct(StringComparer.Ordinal).ToArray();
        var builder = new MqttClientSubscribeOptionsBuilder();
        foreach (var filter in filters)
        {
            MqttTopicValidator.ThrowIfInvalidSubscribe(filter);
            builder.WithTopicFilter(filter, MqttQualityOfServiceLevel.AtLeastOnce);
        }
        var subscribe = filters.Length > 0 ? builder.Build() : null;
        var factory = new MqttClientFactory();
        while (!stoppingToken.IsCancellationRequested)
        {
            using var client = factory.CreateMqttClient();
            var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            client.DisconnectedAsync += _ => { disconnected.TrySetResult(); return Task.CompletedTask; };
            client.ApplicationMessageReceivedAsync += message => Receive(message, stoppingToken);
            try
            {
                var connection = await client.ConnectAsync(options, stoppingToken);
                if (connection.ResultCode != MqttClientConnectResultCode.Success)
                    throw new InvalidOperationException("MQTT connection refused.");
                if (subscribe != null)
                {
                    var result = await client.SubscribeAsync(subscribe, stoppingToken);
                    if (result.Items.Any(item => item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2))
                        throw new InvalidOperationException("MQTT subscription refused.");
                }
                publisher.Client = client;
                await disconnected.Task.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogWarning("MQTT connection or subscription failed ({ErrorType}). Retrying.", ex.GetType().Name);
            }
            finally
            {
                publisher.Client = null;
                if (client.IsConnected)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                    try { await client.DisconnectAsync(new MqttClientDisconnectOptions(), timeout.Token); }
                    catch (Exception ex) { logger.LogWarning("MQTT disconnect failed ({ErrorType}).", ex.GetType().Name); }
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task Receive(MqttApplicationMessageReceivedEventArgs message, CancellationToken stop)
    {
        var topic = message.ApplicationMessage.Topic;
        var payload = message.ApplicationMessage.Payload.ToArray();
        foreach (var handler in handlers)
        {
            if (MqttTopicFilterComparer.Compare(topic, handler.TopicFilter) != MqttTopicFilterCompareResult.IsMatch) continue;
            try { await handler.HandleAsync(topic, payload, stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                message.ProcessingFailed = true;
                logger.LogWarning("MQTT subscriber failed ({ErrorType}).", ex.GetType().Name);
            }
        }
    }
}
