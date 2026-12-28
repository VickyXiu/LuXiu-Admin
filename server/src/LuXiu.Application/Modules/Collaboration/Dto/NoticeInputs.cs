using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>公告内容、发布策略和接收范围。</summary>
/// <param name="Title">标题。</param>
/// <param name="Content">公告正文。</param>
/// <param name="NoticeType">公告类型。</param>
/// <param name="Priority">公告优先级。</param>
/// <param name="AudienceType">受众选择方式。</param>
/// <param name="AudienceIds">指定受众的标识列表。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="ContentVersion">公告正文版本，审批和发布时校验。</param>
/// <param name="AttachmentFileIds">已上传的附件标识集合。</param>
/// <param name="ContentFormat">编辑时可显式切换为 PLAIN 或 HTML，省略沿用原格式。新公告使用系统参数。</param>
public record NoticeInput(string Title, string Content, [Required] string? NoticeType = null,
    [Required] string? Priority = null, [Required] string? AudienceType = null,
    string[]? AudienceIds = null, string? Remark = null, int? Version = null, int? ContentVersion = null, long[]? AttachmentFileIds = null,
    string? ContentFormat = null);

/// <summary>校验公告记录与正文的版本条件。</summary>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="ContentVersion">公告正文版本，审批和发布时校验。</param>
public record NoticeRevision(int? Version, int? ContentVersion);

/// <summary>公告预约时间及版本条件。</summary>
/// <param name="ScheduledAt">预约发布时间。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="ContentVersion">公告正文版本，审批和发布时校验。</param>
public record NoticeSchedule(DateTime? ScheduledAt, int? Version, int? ContentVersion);

/// <summary>公告记录版本条件。</summary>
/// <param name="Version">乐观锁版本号。</param>
public record NoticeVersion(int? Version);
