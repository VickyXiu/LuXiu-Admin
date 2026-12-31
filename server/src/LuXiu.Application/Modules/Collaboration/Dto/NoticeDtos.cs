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

/// <summary>公告附件的公开元数据。</summary>
public record NoticeAttachment(long Id, string OriginalName, long SizeBytes, string ContentType)
{
    /// <summary>附件显示顺序，从一开始。</summary>
    public int SortNo { get; init; }
    /// <summary>是否支持受控预览。</summary>
    public bool CanPreview { get; init; }
}

/// <summary>企业新公告采用的默认值，编辑现有公告时沿用已存设置。</summary>
public record NoticeDefaults(string PublishMode, string ContentFormat, string ReceiptMode, string AttachmentSource);

/// <summary>可由企业管理员更新的公告默认策略。</summary>
public record NoticeDefaultsInput(string PublishMode, string ContentFormat, string ReceiptMode);

/// <summary>每个组织或角色覆盖的不重复人数。同一用户可属于多个角色。</summary>
public record AudienceCount(long Id, string Name, int Count);

/// <summary>按用户去重的发布影响，排除项不返回账号资料。</summary>
public record PublishPreview(Notice Notice, int RecipientCount, AudienceCount[] Departments, AudienceCount[] Roles,
    int ExcludedCount, IReadOnlyDictionary<string, int> Excluded, AudienceUser[] Recipients, bool Truncated);

/// <summary>当前用户的未读公告数与待回执数。</summary>
public record NoticeUnread(int UnreadCount, int PendingReceiptCount);

/// <summary>一种语种的公告标题和正文，空值表示删除对应翻译。</summary>
public record NoticeTranslation(string LangCode, string? Title, string? Content);

/// <summary>公告译文更新，提交当前行版本和内容版本。</summary>
public record NoticeTranslationBatch(int Version, int ContentVersion, NoticeTranslation[] Translations);

/// <summary>用于内容编辑的原文与翻译。</summary>
public record NoticeLanguages(string Title, string Content, int Version, int ContentVersion, NoticeTranslation[] Translations);

/// <summary>公告回执明细与确认统计。</summary>
/// <param name="Items">当前结果列表。</param>
/// <param name="Total">符合条件的总数。</param>
/// <param name="Page">页码，从1开始。</param>
/// <param name="PageSize">每页记录数。</param>
/// <param name="ConfirmedCount">已确认人数。</param>
/// <param name="ExpectedReceiptCount">应确认人数，无法确定时为空。</param>
public record ReceiptPage(List<NoticeReceipt> Items, int Total, int Page, int PageSize, int ConfirmedCount, int? ExpectedReceiptCount);
