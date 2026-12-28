namespace LuXiu.Application;

/// <summary>按时间段生效的个人离岗代理。</summary>
[SugarTable("oa_process_delegate")]
[SugarIndex("ix_oa_delegate_1", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(Status), OrderByType.Asc, false)]
public sealed class OaDelegate : EntityBaseTenant
{
    /// <summary>委托人。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>代理账号。</summary>
    [SugarColumn(ColumnName = "agent_id")]
    public long AgentId { get; set; }
    /// <summary>开始时间，含。</summary>
    [SugarColumn(ColumnName = "starts_at")]
    public DateTime StartsAt { get; set; }
    /// <summary>结束时间，不含。</summary>
    [SugarColumn(ColumnName = "ends_at")]
    public DateTime EndsAt { get; set; }
    /// <summary>启用状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
}
