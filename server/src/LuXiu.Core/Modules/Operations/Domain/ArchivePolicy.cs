namespace LuXiu.Core;

internal static class ArchivePolicy
{
    internal static void Validate(ArchiveInput input)
    {
        if (input.AuditRetentionDays is < 1 or > 3650 || input.RuntimeRetentionDays is < 1 or > 3650)
            throw new Fault(ErrorCodes.ArchiveInvalid);
    }

    internal static bool Due(DateTime now, DateTime? last, TimeZoneInfo zone, TimeOnly runAt)
    {
        DateTime Local(DateTime value) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), zone);
        var local = Local(now);
        return TimeOnly.FromDateTime(local) >= runAt && (last == null || Local(last.Value).Date < local.Date);
    }
}
