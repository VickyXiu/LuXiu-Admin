using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>日志归档来源和保留天数。每日时刻采用 HH:mm 格式，省略或留空保留原调度。</summary>
public record ArchiveInput([Required] int? AuditRetentionDays, [Required] int? RuntimeRetentionDays, [Required] bool? AutoArchiveEnabled, int? Version,
    [Required] int? OpenApiRetentionDays = null, [Required] int? TaskRetentionDays = null, [Required] bool? AuditEnabled = null, [Required] bool? RuntimeEnabled = null,
    [Required] bool? OpenApiEnabled = null, [Required] bool? TaskEnabled = null, string? RunAt = null);

/// <summary>本次归档行数及完成时间。</summary>
public record ArchiveSummary(int AuditCount, int RuntimeCount, DateTime ArchivedAt, int OpenApiCount = 0, int TaskCount = 0);

/// <summary>运行日志查询条件。</summary>
public sealed class RuntimeQuery : AuditQuery
{
    /// <summary>筛选 INFO、WARN 或 ERROR。</summary>
    public string? Level { get; set; }
}

/// <summary>可配置的归档周期、时区和单次执行预算。</summary>
public record ArchiveLimits(int MinDays, int MaxDays, string TimeZone, string[] Sources, int BatchSize, int MaxRunSeconds);
