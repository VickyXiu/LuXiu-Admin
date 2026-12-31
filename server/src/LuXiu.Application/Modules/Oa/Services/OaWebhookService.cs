using System.Globalization;
using System.Net;
using Yitter.IdGenerator;

namespace LuXiu.Application;

/// <summary>定义、版本和投递共用的回调配置保护与事件出箱。</summary>
public sealed class OaWebhookService(SecretValueService secrets, IEventPublisher publisher)
{
    private static string Purpose(Store store, long definitionId) => $"oa:webhook:{store.Owner}:{definitionId}";
    private static Fault Invalid() => new(ErrorCodes.OaWebhookInvalid);

    private OaWebhookInput Read(Store store, long definitionId, string cipher) =>
        OaFlowService.Read<OaWebhookInput>(secrets.Reveal(Purpose(store, definitionId), cipher));

    internal OaWebhookInfo? Info(Store store, OaDefinition row)
    {
        if (row.WebhookCipher == null) return null;
        var config = Read(store, row.Id, row.WebhookCipher);
        return new(config.Url, config.Events, true);
    }

    internal static bool ValidUrl(string? value)
    {
        if (value is not { Length: >= 10 and <= 1024 } || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)) ||
            value.Contains('\\') || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || uri.UserInfo != "" || uri.Fragment != "" ||
            uri.Query != "" || uri.Port <= 0) return false;
        var host = uri.IdnHost.TrimEnd('.');
        if (IPAddress.TryParse(host, out var ip)) return PublicHttp.IsPublic(ip);
        return uri.HostNameType == UriHostNameType.Dns && host.Contains('.') &&
            !host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);
    }

    internal string? Protect(Store store, OaDefinition row, OaWebhookInput? input)
    {
        if (input == null) return null;
        if (!ValidUrl(input.Url) || input.Events is not { Length: > 0 } ||
            input.Events.Length != input.Events.Distinct().Count() ||
            input.Events.Any(e => e is not ("START" or "ARRIVE" or "APPROVE" or "REJECT" or "RETURN" or "WITHDRAW" or
                "TIMEOUT" or "APPROVED" or "REJECTED" or "TERMINATED"))) throw Invalid();
        var secret = input.Secret;
        if (SecretValueService.Keep(secret))
        {
            if (row.WebhookCipher == null) throw Invalid();
            var previous = Read(store, row.Id, row.WebhookCipher);
            if (previous.Url != input.Url) throw Invalid();
            secret = previous.Secret;
        }
        if (secret is not { Length: >= 16 and <= 256 } || secret.Any(char.IsControl)) throw Invalid();
        return secrets.Protect(Purpose(store, row.Id), OaFlowService.Write(input with { Secret = secret }), "");
    }

    internal OaWebhookInput Frozen(Store store, OaVersion version) =>
        Read(store, version.DefinitionId, version.WebhookCipher ?? throw Invalid());

    internal void Enqueue(Store store, OaVersion version, OaInstance row,
        List<(string Type, string Key, long? TaskId)> events, DateTime now)
    {
        if (version.WebhookCipher == null || events.Count == 0) return;
        var rules = Frozen(store, version);
        // 首次投递在提交后即可认领，避免 MySQL 整秒列把时间进位到下一秒。事件正文仍保留原始时间。
        var due = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        // 事件只含关联标识和状态，不传表单字段、评论、签名或人员资料。
        var deliveries = events.Where(e => rules.Events.Contains(e.Type)).Select(e =>
        {
            var id = YitIdHelper.NextId();
            return new OaDelivery
            {
                Id = id, DefinitionId = version.DefinitionId, ProcessVersionId = version.Id, InstanceId = row.Id,
                EventType = e.Type, NodeKey = e.Key, Status = "PENDING", NextAttemptAt = due,
                Payload = OaFlowService.Write(new
                {
                    eventId = id.ToString(CultureInfo.InvariantCulture), eventType = e.Type, occurredAt = now,
                    tenantId = store.Owner.ToString(), definitionId = version.DefinitionId.ToString(), version.Code,
                    row.ProcessVersion, instanceId = row.Id.ToString(), row.SerialNo, row.BusinessType, row.BusinessKey,
                    row.Status, nodeKey = e.Key, taskId = e.TaskId?.ToString()
                })
            };
        }).ToArray();
        store.AddRange(deliveries);
        foreach (var delivery in deliveries) publisher.Publish(store, new OaDeliveryRequested(delivery.Id));
    }
}
