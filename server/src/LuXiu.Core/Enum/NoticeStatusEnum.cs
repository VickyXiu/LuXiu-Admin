namespace LuXiu.Core;

/// <summary>公告状态。</summary>
[DictEnum("notice_status")]
public enum NoticeStatusEnum
{
    /// <summary>草稿。</summary>
    [Option("DRAFT", "草稿", "Draft", "info")] Draft,
    /// <summary>已审批。</summary>
    [Option("APPROVED", "已审批", "Approved", "success")] Approved,
    /// <summary>已预约。</summary>
    [Option("SCHEDULED", "已预约", "Scheduled", "primary")] Scheduled,
    /// <summary>已发布。</summary>
    [Option("PUBLISHED", "已发布", "Published", "success")] Published,
    /// <summary>待确认。</summary>
    [Option("RECONFIRM", "待确认", "To confirm", "warning")] Reconfirm,
    /// <summary>已撤回。</summary>
    [Option("WITHDRAWN", "已撤回", "Withdrawn", "info")] Withdrawn,
}
