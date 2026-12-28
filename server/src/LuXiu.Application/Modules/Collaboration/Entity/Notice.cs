using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>租户公告及审批、发布与回执状态。</summary>
[SugarTable("sys_notice")]
[SugarIndex("ix_notice_due", nameof(TenantId), OrderByType.Asc, nameof(Status), OrderByType.Asc, nameof(ScheduledAt), OrderByType.Asc, false)]
public sealed class Notice : EntityBaseTenantOrg
{
    /// <summary>标题。</summary>
    [SugarColumn(ColumnName = "title", Length = 200)]
    public string Title { get; set; } = "";
    /// <summary>公告正文。</summary>
    [SugarColumn(ColumnName = "content", ColumnDataType = "longtext")]
    public string Content { get; set; } = "";
    /// <summary>正文格式。</summary>
    [SugarColumn(ColumnName = "content_format", Length = 16)]
    public string ContentFormat { get; set; } = "";
    /// <summary>公告类型。</summary>
    [SugarColumn(ColumnName = "notice_type", Length = 64)]
    public string NoticeType { get; set; } = "";
    /// <summary>公告优先级。</summary>
    [SugarColumn(ColumnName = "priority", Length = 64)]
    public string Priority { get; set; } = "";
    /// <summary>发布方式。</summary>
    [SugarColumn(ColumnName = "publish_mode", Length = 16)]
    public string PublishMode { get; set; } = "";
    /// <summary>回执方式。</summary>
    [SugarColumn(ColumnName = "receipt_mode", Length = 16)]
    public string ReceiptMode { get; set; } = "";
    /// <summary>受众选择方式。</summary>
    [SugarColumn(ColumnName = "audience_type", Length = 16)]
    public string AudienceType { get; set; } = "";
    /// <summary>序列化的受众标识。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "audience_ids", ColumnDataType = "text")]
    public string AudienceJson { get; set; } = "[]";
    /// <summary>公告当前的审批或发布状态。</summary>
    [SugarColumn(ColumnName = "status", Length = 16)]
    public string Status { get; set; } = "DRAFT";
    /// <summary>预约发布时间。</summary>
    [SugarColumn(ColumnName = "scheduled_at", IsNullable = true)]
    public DateTime? ScheduledAt { get; set; }
    /// <summary>发布时间。</summary>
    [SugarColumn(ColumnName = "published_at", IsNullable = true)]
    public DateTime? PublishedAt { get; set; }
    /// <summary>审批人标识。</summary>
    [SugarColumn(ColumnName = "approved_by", IsNullable = true)]
    public long? ApprovedBy { get; set; }
    /// <summary>审批人姓名。</summary>
    [SugarColumn(ColumnName = "approved_by_name", Length = 64)]
    public string ApprovedByName { get; set; } = "";
    /// <summary>审批通过时间。</summary>
    [SugarColumn(ColumnName = "approved_at", IsNullable = true)]
    public DateTime? ApprovedAt { get; set; }
    /// <summary>公告正文版本，审批和发布时校验。</summary>
    [SugarColumn(ColumnName = "content_version")]
    public int ContentVersion { get; set; } = 1;
    /// <summary>应确认人数，无法确定时为空。</summary>
    [SugarColumn(ColumnName = "expected_receipt_count", IsNullable = true)]
    public int? ExpectedReceiptCount { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";

    /// <summary>指定受众的标识列表。</summary>
    [SugarColumn(IsIgnore = true)]
    public string[] AudienceIds
    {
        get => JsonSerializer.Deserialize<string[]>(AudienceJson)!;
        set => AudienceJson = JsonSerializer.Serialize(value);
    }
    /// <summary>当前用户在此状态下可执行的操作。</summary>
    [SugarColumn(IsIgnore = true)] public List<string> AvailableActions { get; set; } = [];
    /// <summary>本人是否已确认。</summary>
    [SugarColumn(IsIgnore = true)] public bool Confirmed => ConfirmedAt.HasValue;
    /// <summary>回执确认时间。</summary>
    [SugarColumn(IsIgnore = true)] public DateTime? ConfirmedAt { get; set; }
    /// <summary>已确认人数。</summary>
    [SugarColumn(IsIgnore = true)] public int ConfirmedCount { get; set; }
    /// <summary>本租户附件标识。</summary>
    [SugarColumn(ColumnName = "attachment_file_ids", ColumnDataType = "longtext", IsJson = true, IsNullable = true)]
    public long[] AttachmentFileIds { get; set; } = [];
    /// <summary>公告中可下载的附件信息。</summary>
    [SugarColumn(IsIgnore = true)]
    public NoticeAttachment[] Attachments { get; set; } = [];
    /// <summary>发布时冻结的组织受众。</summary>
    [SugarColumn(ColumnName = "recipient_snapshot", ColumnDataType = "longtext", IsJson = true, IsNullable = true), JsonIgnore]
    public long[]? RecipientSnapshot { get; set; }
    /// <summary>公告翻译，跟随内容版本审批。</summary>
    [SugarColumn(ColumnName = "localized_content", ColumnDataType = "longtext", IsNullable = true), JsonIgnore]
    public string? LocalizedContent { get; set; }

    /// <summary>本人已打开该公告。</summary>
    [SugarColumn(IsIgnore = true)]
    public bool Read { get; set; }

    /// <summary>本人首次打开时间。</summary>
    [SugarColumn(IsIgnore = true)]
    public DateTime? ReadAt { get; set; }

    /// <summary>管理统计中的实际阅读人数。</summary>
    [SugarColumn(IsIgnore = true)]
    public int? ReadCount { get; set; }

    /// <summary>当前受众中尚未打开的人数。</summary>
    [SugarColumn(IsIgnore = true)]
    public int? UnreadCount { get; set; }
}
