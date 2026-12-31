namespace LuXiu.Core;

/// <summary>仅记录准许披露的业务属性，排除密钥、联系方式、正文、参数值及框架状态。</summary>
public sealed class AuditChangeService
{
    private readonly List<object> changes = [];
    /// <summary>当前请求的非敏感前后值。</summary>
    public string? Snapshot() => changes.Count == 0 ? null : JsonSerializer.Serialize(changes, JsonSerializerOptions.Web);
    internal void Capture<T>(T? before, T after) where T : EntityBase
    {
        if (changes.Count >= 100) return;
        foreach (var p in typeof(T).GetProperties().Where(p => p.Name is "Status" or "SortNo" or "Visible" or
            "Name" or "Title" or "ParentId" or "OrgId" or "PosId" or "IsDeleted" or "DataScope" or "IsDefault" or
            "UserId" or "RoleId" or "OwnerUserId" or "Visibility" or "CronExpression" or "MisfirePolicy" or "ExpireTime" or
            "RevokedAt" or "IsPrimary" or "ExpiresAt" or "Enabled" or "Maintenance" or "RateLimitPerMin" or
            "DefaultKeyId" or "RecordMode" or "BatchLimit" or "RetryLimit" or "IdempotencyMinutes" or "KeyLifetimeDays" or
            "AuditRetentionDays" or "RuntimeRetentionDays" or "TaskRetentionDays" or "OpenApiRetentionDays" or "AutoArchiveEnabled"))
        {
            if (changes.Count >= 100) break;
            var old = before == null ? null : p.GetValue(before);
            var value = p.GetValue(after);
            if (!Equals(old, value)) changes.Add(new { entity = typeof(T).Name, id = after.Id.ToString(),
                field = JsonNamingPolicy.CamelCase.ConvertName(p.Name), before = old, after = value });
        }
    }
}
