namespace LuXiu.Application;

/// <summary>实际打开记录，独立于自动或手工确认回执。</summary>
[SugarTable("sys_notice_read")]
[SugarIndex("uq_notice_read", nameof(TenantId), OrderByType.Asc, nameof(NoticeId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class NoticeRead : EntityBaseTenant
{
    /// <summary>公告编号。</summary>
    [SugarColumn(ColumnName = "notice_id")]
    public long NoticeId { get; set; }
    /// <summary>阅读人编号。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
}
