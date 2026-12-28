namespace LuXiu.Application;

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
