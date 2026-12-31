namespace LuXiu.Core;

/// <summary>内置定时任务种子。</summary>
[SeedOrder(50)]
public sealed class ScheduledTaskSeed(IConfiguration cfg) : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main, cfg);

    /// <summary>审批节点时限检查。</summary>
    public const string Approval = "oa_sla";
    /// <summary>预约公告任务编码。</summary>
    public const string Notices = "notice_publish";
    /// <summary>到期回收站对象清理。</summary>
    public const string Purge = "file_purge";
    /// <summary>日志归档。</summary>
    public const string Archive = "log_archive";
    /// <summary>租户到期提醒。</summary>
    public const string Expiry = "tenant_expiry";

    /// <summary>补齐缺失的内置定时任务。</summary>
    public const string Replay = "log_replay";
    /// <summary>实例心跳。</summary>
    public const string Presence = "notice_presence";
    /// <summary>邮件投递。</summary>
    public const string Mail = "mail_delivery";
    /// <summary>过期开放应用撤销。</summary>
    public const string Revoke = "api_key_revocation";

    internal static bool Local(string code) => code is Replay or Presence;
    internal static bool Business(string code) => code is Approval or Notices or Purge or Archive;
    internal static bool Known(string code) => code is Approval or Notices or Expiry or Archive or Purge or Replay or Presence or Mail or Revoke;

    /// <summary>补齐任务目录和日志策略。</summary>
    public static void Apply(Store main, IConfiguration cfg)
    {
        if (!main.Rows<LogArchiveSetting>().Any())
        {
            var initial = cfg.GetSection("LogArchive:InitialPolicy");
            main.Add(new LogArchiveSetting
            {
                Id = SeedId.For<LogArchiveSetting>("default"),
                AuditRetentionDays = initial.SeedNumber("AuditRetentionDays", 90, max: 3650),
                RuntimeRetentionDays = initial.SeedNumber("RuntimeRetentionDays", 30, max: 3650),
                AutoArchiveEnabled = initial.SeedSwitch("AutoArchiveEnabled", true),
                OpenApiRetentionDays = initial.SeedNumber("OpenApiRetentionDays", 90, max: 3650),
                TaskRetentionDays = initial.SeedNumber("TaskRetentionDays", 30, max: 3650),
                RuntimeEnabled = initial.SeedSwitch("RuntimeEnabled", true), AuditEnabled = initial.SeedSwitch("AuditEnabled", true),
                OpenApiEnabled = initial.SeedSwitch("OpenApiEnabled", true), TaskEnabled = initial.SeedSwitch("TaskEnabled", true),
                RunAt = "00:00"
            });
        }
        EnsureApproval(main, cfg);
        static string Interval(int ms) => ms == 60000 ? "0 * * * * *" :
            ms is > 0 and < 60000 && ms % 1000 == 0 ? $"*/{ms / 1000} * * * * *" : $"{ms}ms";
        var at = main.Rows<LogArchiveSetting>().First().RunAt is { } time
            ? TimeOnly.ParseExact(time, "HH:mm", System.Globalization.CultureInfo.InvariantCulture) : TimeOnly.MinValue;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ParameterService.Resolve(main, cfg, null, "log_archive.zone"));
        var policy = cfg.RequiredText("TaskSchedule:MisfirePolicy");
        if (policy is not ("SKIP" or "DEFAULT" or "IGNORE" or "FIRE_ONCE")) throw new InvalidOperationException("TaskSchedule:MisfirePolicy");
        foreach (var (code, name, cron) in new[] { (Notices, "公告预约发布扫描", Interval(cfg.Number("Notice:TickMs"))),
                     (Replay, "运行日志补写", Interval(cfg.Number("RuntimeLog:RetryMs"))),
                     (Presence, "公告调度心跳", Interval(cfg.Number("TaskSchedule:PresenceMs"))),
                     (Mail, "邮件投递", ParameterService.Resolve(main, cfg, null, "mail.delivery_interval_ms") + "ms"),
                     (Revoke, "过期开放应用撤销", Interval(cfg.Number("TaskSchedule:KeyTickMs"))),
                     (Purge, "文件回收站清理", Interval(cfg.Number("Files:CleanupIntervalMs"))),
                     (Expiry, "租户到期提醒统计", Interval(cfg.Number("Tenants:TickMs"))), (Archive, "日志归档", $"0 {at.Minute} {at.Hour} * * *") })
            if (!main.Rows<ScheduledTask>().Any(t => t.Code == code))
                main.Add(new ScheduledTask { Id = SeedId.For<ScheduledTask>(code), Code = code, Name = name, CronExpression = cron, MisfirePolicy = policy,
                    NextRunAt = TaskSchedule.Next(cron, DateTime.UtcNow, zone) });
    }

    internal static void EnsureApproval(Store store, IConfiguration cfg)
    {
        if (store.Rows<ScheduledTask>().Any(t => t.Code == Approval)) return;
        var interval = ParameterService.Resolve(store, cfg, null, ParameterSeed.ApprovalInterval) + "ms";
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ParameterService.Resolve(store, cfg, null, "log_archive.zone"));
        store.Add(new ScheduledTask
        {
            Id = SeedId.For<ScheduledTask>(Approval), Code = Approval, Name = "审批时限扫描", CronExpression = interval,
            MisfirePolicy = cfg.RequiredText("TaskSchedule:MisfirePolicy"),
            NextRunAt = TaskSchedule.Next(interval, DateTime.UtcNow, zone)
        });
    }
}
