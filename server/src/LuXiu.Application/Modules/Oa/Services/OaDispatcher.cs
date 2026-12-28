using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace LuXiu.Application;

/// <summary>带租约的持久回调。短事务认领，网络请求不占用审批或数据库事务。</summary>
public sealed class OaDispatcher(Database db, OaHooks hooks, IHttpClientFactory clients, TimeProvider clock,
    IConfiguration cfg, ILogger<OaDispatcher> logger)
{
    internal const string ClientName = "oa-delivery";

    /// <summary>按租户分批投递应发送的事件，失败只影响当前事件。</summary>
    public async Task Poll(CancellationToken cancellation)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var tenants = db.Main.Rows<Tenant>().Where(t => t.Status == 1 && (t.ExpireTime == null || t.ExpireTime > now)).ToList();
        foreach (var tenant in tenants)
        {
            cancellation.ThrowIfCancellationRequested();
            try { await Deliver(db.For(tenant), cancellation); }
            catch (Exception error) when (!cancellation.IsCancellationRequested)
            {
                logger.LogWarning("Approval callback scan failed for {Tenant} ({Type})", tenant.Id, error.GetType().Name);
            }
        }
    }

    internal async Task Deliver(Store store, CancellationToken cancellation)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var pending = store.Rows<OaDelivery>().Where(d => d.NextAttemptAt <= now)
            .OrderBy(d => d.NextAttemptAt).OrderBy(d => d.Id).Take(50).ToList();
        if (pending.Count == 0) return;
        var retries = int.Parse(Parameters.Resolve(store, cfg, null, "oa.webhook_retries"), CultureInfo.InvariantCulture);
        using var client = clients.CreateClient(ClientName);
        foreach (var item in pending)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var instant = clock.GetUtcNow();
                item.Status = "SENDING";
                item.NextAttemptAt = instant.AddMinutes(1).UtcDateTime;
                item.LastAttemptAt = instant.UtcDateTime;
                item.Attempts++;
                store.Save(item, item.Version);
                var (ok, result) = await Send(client, store, item, instant, cancellation);
                item.LastResult = result;
                item.HistoryJson = OaFlow.Write(item.History.Append(new(instant.UtcDateTime, result)));
                item.Status = ok ? "DELIVERED" : item.Attempts > retries ? "FAILED" : "RETRY";
                item.NextAttemptAt = item.Status == "RETRY"
                    ? clock.GetUtcNow().AddSeconds(Math.Min(3600, 10 * Math.Pow(2, item.Attempts - 1))).UtcDateTime : null;
                store.Save(item, item.Version);
            }
            catch (Fault fault) when (fault.Code == ErrorCodes.VersionConflict) { /* 另一个实例已认领或接管过期租约。 */ }
        }
    }

    private async Task<(bool Success, string Result)> Send(HttpClient client, Store store, OaDelivery item,
        DateTimeOffset instant, CancellationToken cancellation)
    {
        try
        {
            var version = store.Get<OaVersion>(item.ProcessVersionId);
            if (version.DefinitionId != item.DefinitionId) return (false, "CONFIG");
            var config = hooks.Frozen(store, version);
            if (!OaHooks.ValidUrl(config.Url)) return (false, "CONFIG");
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
