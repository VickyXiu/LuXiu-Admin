namespace LuXiu.Core;

/// <summary>使用上海自然日，统一列表、详情与首页的到期边界。</summary>
public sealed class ExpiryCalendar(DateTimeOffset instant)
{
    /// <summary>统计使用的时区标识。</summary>
    public const string Zone = "Asia/Shanghai";
    private static readonly TimeZoneInfo Shanghai = TimeZoneInfo.FindSystemTimeZoneById(Zone);
    /// <summary>当前请求的统一统计时点。</summary>
    public DateTimeOffset Now { get; } = TimeZoneInfo.ConvertTime(instant, Shanghai);

    /// <summary>将按 UTC 存储的时间转换为上海时间，数据库读回的值可能未标记 Kind。</summary>
    public static DateTime ToShanghaiTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Shanghai);

    /// <summary>到期日当天剩余零天。</summary>
    public int Remaining(DateTime utc) => (ToShanghaiTime(utc).Date - Now.Date).Days;

    /// <summary>返回含起点、不含终点的 UTC 统计区间。</summary>
    public (DateTime Start, DateTime End) Bounds(string bucket)
    {
        var today = TimeZoneInfo.ConvertTimeToUtc(Now.Date, Shanghai);
        return (today, today.AddDays(bucket switch
        {
            "EXPIRING_30D" => 31, "EXPIRING_7D" => 8, "UPDATED_TODAY" or "EXPIRED" => 1,
            _ => throw new Fault(ErrorCodes.ExpiryBucketInvalid)
        }));
    }
}
