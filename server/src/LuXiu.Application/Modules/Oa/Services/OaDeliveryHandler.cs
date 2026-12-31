using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;

namespace LuXiu.Application;

internal sealed record OaDeliveryRequested(long DeliveryId, int CompletedAttempts = 0) : IExternalDelivery;

/// <summary>CAP 持久化每次投递及退避，命名客户端的 Polly 管道负责超时与熔断。HTTP 不占用审批事务。</summary>
internal sealed class OaDeliveryHandler(OaWebhookService hooks, IHttpClientFactory clients, TimeProvider clock,
    IConfiguration cfg, IDistributedLock locks, IEventPublisher events, IHostApplicationLifetime lifetime) : IExternalDeliveryHandler<OaDeliveryRequested>
{
    internal const string ClientName = "oa-delivery";

    public async Task Deliver(Store store, OaDeliveryRequested request, CancellationToken stop)
    {
        using var lease = locks.TryAcquire($"oa:delivery:{store.Owner}:{request.DeliveryId}")
            ?? throw new InvalidOperationException("Approval callback already in progress.");
        using var active = CancellationTokenSource.CreateLinkedTokenSource(lease.Lost, stop, lifetime.ApplicationStopping);
        var token = active.Token;
        var item = store.Get<OaDelivery>(request.DeliveryId);
        // 同一事件可能因确认丢失再次出现。只允许和已落库历史匹配的那一次发起请求。
        var history = item.History;
        if (item.Status is "DELIVERED" or "FAILED" || history.Length != request.CompletedAttempts) return;
        var retries = int.Parse(ParameterService.Resolve(store, cfg, null, "oa.webhook_retries"), CultureInfo.InvariantCulture);
        using var client = clients.CreateClient(ClientName);
        token.ThrowIfCancellationRequested();
        var instant = clock.GetUtcNow();
        item.Status = "SENDING";
        item.NextAttemptAt = instant.Add(client.Timeout).UtcDateTime;
        item.LastAttemptAt = instant.UtcDateTime;
        item.Attempts++;
        store.Save(item, item.Version);

        var result = await Send(client, store, item, instant, token);
        token.ThrowIfCancellationRequested();
        var completed = history.Length + 1;
        item.LastResult = result.Result;
        item.HistoryJson = OaFlowService.Write(history.Append(new(instant.UtcDateTime, result.Result)));
        item.Status = result.Success ? "DELIVERED" : completed > retries ? "FAILED" : "RETRY";
        item.NextAttemptAt = null;
        store.Atomic(() =>
        {
            if (item.Status == "RETRY")
            {
                // 保持首轮约十秒、最长一小时。抖动错开同一批失败回调，延迟由 CAP 调度。
                var seconds = Math.Min(3600, (10 << (completed - 1)) * (0.8 + Random.Shared.NextDouble() * 0.4));
                var delay = TimeSpan.FromSeconds(seconds);
                item.NextAttemptAt = clock.GetUtcNow().Add(delay).UtcDateTime;
                events.PublishAfter(store, new OaDeliveryRequested(item.Id, completed), delay);
            }
            return store.Save(item, item.Version);
        });
    }

    private async Task<(bool Success, string Result)> Send(HttpClient client, Store store, OaDelivery item,
        DateTimeOffset instant, CancellationToken cancellation)
    {
        try
        {
            var version = store.Get<OaVersion>(item.ProcessVersionId);
            if (version.DefinitionId != item.DefinitionId) return (false, "CONFIG");
            var config = hooks.Frozen(store, version);
            if (!OaWebhookService.ValidUrl(config.Url)) return (false, "CONFIG");
            var timestamp = instant.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(config.Secret!),
                Encoding.UTF8.GetBytes(timestamp + "." + item.Payload));
            using var request = new HttpRequestMessage(HttpMethod.Post, config.Url)
            {
                Content = new StringContent(item.Payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-LuXiu-Event-Id", item.Id.ToString(CultureInfo.InvariantCulture));
            request.Headers.Add("X-LuXiu-Timestamp", timestamp);
            request.Headers.Add("X-LuXiu-Signature", "sha256=" + Convert.ToHexStringLower(signature));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            return (response.IsSuccessStatusCode, ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return (false, "TIMEOUT"); }
        catch (Exception error) when (!cancellation.IsCancellationRequested)
        {
            // 第三方响应和异常文本可能包含凭证，绝不写入日志或返回给调用者。
            return (false, error is CryptographicException or Fault ? "CONFIG" : "TRANSPORT");
        }
    }
}
