namespace LuXiu.Core;

/// <summary>按上海日历日计算的租户到期统计。</summary>
public sealed class TenantExpiryService(TimeProvider clock)
{
    private readonly ExpiryCalendar calendar = new(clock.GetUtcNow());

    /// <summary>补充剩余天数。</summary>
    public Tenant Describe(Tenant t)
    {
        if (t.ExpireTime is { } end)
            t.RemainingDays = calendar.Remaining(end);
        return t;
    }

    /// <summary>按到期分组筛选租户。</summary>
    public ISugarQueryable<Tenant> Filter(ISugarQueryable<Tenant> rows, string? bucket)
    {
        if (string.IsNullOrEmpty(bucket)) return rows;
        var (today, until) = calendar.Bounds(bucket);
        return bucket switch
        {
            "UPDATED_TODAY" => rows.Where(t => t.ExpiryUpdatedAt >= today && t.ExpiryUpdatedAt < until),
            "EXPIRED" => rows.Where(t => t.Status == 1 && t.ExpireTime < today),
            "EXPIRING_7D" or "EXPIRING_30D" => rows.Where(t => t.Status == 1 && t.ExpireTime >= today && t.ExpireTime < until),
            _ => throw new Fault(ErrorCodes.ExpiryBucketInvalid)
        };
    }

    /// <summary>统计各分组租户数。</summary>
    public ExpirySummary Summary(Store main)
    {
        int Count(string bucket) => Filter(main.Rows<Tenant>(), bucket).Count();
        return new(main.Rows<Tenant>().Count(t => t.Status == 1),
            main.Rows<Tenant>().Count(t => t.Status == 2),
            Count("EXPIRING_30D"), Count("EXPIRING_7D"), Count("EXPIRED"), Count("UPDATED_TODAY"), calendar.Now, ExpiryCalendar.Zone);
    }
}
