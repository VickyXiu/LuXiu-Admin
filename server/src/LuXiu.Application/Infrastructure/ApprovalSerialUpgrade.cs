using System.Globalization;

namespace LuXiu.Application;

/// <summary>一次性升级物理库内的审批单号和站内通知。分批只更新展示字段，保留流程版本与审计信息。</summary>
internal static class ApprovalSerialUpgrade
{
    internal static void Apply(Store store)
    {
        // 主库的默认过滤器只允许访问平台数据，这里必须覆盖同一物理库内的所有企业。
        var instances = store.Rows<OaInstance>().ClearFilter().Where(i => i.SerialNo.StartsWith("OA-"))
            .Select(i => new OaInstance { Id = i.Id, SerialNo = i.SerialNo, CreatedAt = i.CreatedAt });
        foreach (var page in Pages(instances))
        {
            var changes = page.Where(i => TryReadInstanceId(i.SerialNo, out var id) && id == i.Id).ToList();
            if (changes.Count == 0) continue;
            foreach (var row in changes) row.SerialNo = OaSerialNumber.Create(row.CreatedAt);
            store.Db.Updateable(changes).UpdateColumns(i => i.SerialNo).ExecuteCommand();
        }

        // 审批单更新与摘要更新可分别重试。仅替换匹配同一企业审批单的旧前缀，不改动用户内容。
        var types = Inbox.ApprovalTypes;
        var messages = store.Rows<Notification>().ClearFilter()
            .Where(n => types.Contains(n.BusinessType) && n.Summary.StartsWith("OA-"))
            .Select(n => new Notification { Id = n.Id, TenantId = n.TenantId, Summary = n.Summary });
        foreach (var page in Pages(messages))
        {
            var pending = new List<(Notification Message, long InstanceId, int End)>();
            foreach (var message in page)
            {
                var end = message.Summary.IndexOf(" · ", StringComparison.Ordinal);
                if (end > 0 && TryReadInstanceId(message.Summary.AsSpan(0, end), out var id))
                    pending.Add((message, id, end));
            }
            if (pending.Count == 0) continue;
            var ids = pending.Select(p => p.InstanceId).Distinct().ToArray();
            var serials = store.Rows<OaInstance>().ClearFilter().Where(i => ids.Contains(i.Id))
                .Select(i => new { i.Id, i.TenantId, i.SerialNo }).ToList().ToDictionary(i => (i.TenantId, i.Id), i => i.SerialNo);
            var changes = new List<Notification>();
            foreach (var (message, id, end) in pending)
            {
                if (!serials.TryGetValue((message.TenantId, id), out var serial)) continue;
                message.Summary = serial + message.Summary[end..];
                changes.Add(message);
            }
            if (changes.Count != 0) store.Db.Updateable(changes).UpdateColumns(n => n.Summary).ExecuteCommand();
        }
    }

    // 仅处理旧系统直接使用雪花主键的单号，短编号和自定义编号原样保留。
    private static bool TryReadInstanceId(ReadOnlySpan<char> serial, out long id)
    {
        const string prefix = "OA-";
        id = 0;
        return serial.Length >= prefix.Length + 15 && serial.StartsWith(prefix, StringComparison.Ordinal)
            && serial[prefix.Length] != '0'
            && long.TryParse(serial[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    private static IEnumerable<List<T>> Pages<T>(ISugarQueryable<T> rows) where T : EntityBase, new()
    {
        long cursor = 0;
        while (true)
        {
            var page = rows.Clone().Where(x => x.Id > cursor).OrderBy(x => x.Id).Take(200).ToList();
            if (page.Count == 0) yield break;
            cursor = page[^1].Id;
            yield return page;
        }
    }
}
