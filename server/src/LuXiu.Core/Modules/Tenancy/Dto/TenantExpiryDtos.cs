namespace LuXiu.Core;

/// <summary>按上海日历日统计的租户到期与续期情况。</summary>
/// <param name="EnabledCount">启用租户数。</param>
/// <param name="DisabledCount">停用租户数。</param>
/// <param name="Expiring30DaysCount">三十天内到期的租户数。</param>
/// <param name="Expiring7DaysCount">七天内到期的租户数。</param>
/// <param name="ExpiredCount">已到期租户数。</param>
/// <param name="UpdatedTodayCount">今日更新到期时间的租户数。</param>
/// <param name="AsOfTime">统计时点。</param>
/// <param name="TimeZone">统计时区。</param>
public record ExpirySummary(int EnabledCount, int DisabledCount, int Expiring30DaysCount, int Expiring7DaysCount,
    int ExpiredCount, int UpdatedTodayCount, DateTimeOffset AsOfTime, string TimeZone);

/// <summary>提醒计划设置。</summary>
public record ReminderInput(int[] Days, string Channel, string SystemChannel, int Version);
