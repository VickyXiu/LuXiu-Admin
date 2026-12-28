namespace LuXiu.Application;

/// <summary>公告发布方式。</summary>
[DictEnum("notice_publish_mode")]
public enum NoticePublishModeEnum
{
    /// <summary>直接发布。</summary>
    [Option("DIRECT", "直接发布", "Direct", "")] Direct,
    /// <summary>审批发布。</summary>
    [Option("APPROVAL", "审批发布", "Approval", "")] Approval,
}
