namespace LuXiu.Application;

/// <summary>用户对指定公告的阅读确认记录。</summary>
[SugarTable("sys_notice_receipt")]
[SugarIndex("uq_notice_receipt_tenant_notice_user", nameof(TenantId), OrderByType.Asc, nameof(NoticeId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class NoticeReceipt : EntityBaseTenant
{
    /// <summary>公告标识。</summary>
    [SugarColumn(ColumnName = "notice_id")]
    public long NoticeId { get; set; }
    /// <summary>用户标识。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>用户名称。</summary>
    [SugarColumn(ColumnName = "user_name", Length = 64)]
    public string UserName { get; set; } = "";
    /// <summary>组织名称。</summary>
    [SugarColumn(ColumnName = "org_name", Length = 100)]
    public string OrgName { get; set; } = "";
    /// <summary>公告正文版本，审批和发布时校验。</summary>
    [SugarColumn(ColumnName = "content_version")]
    public int ContentVersion { get; set; } = 1;
    /// <summary>回执方式。</summary>
    [SugarColumn(ColumnName = "receipt_mode", Length = 16)]
    public string ReceiptMode { get; set; } = "";
    /// <summary>回执确认时间。</summary>
    [SugarColumn(ColumnName = "confirmed_at")]
    public DateTime ConfirmedAt { get; set; }
}
