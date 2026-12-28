namespace LuXiu.Core;

/// <summary>已提交但尚未完成处理的领域事件。</summary>
[SugarTable("sys_event_outbox")]
[SugarIndex("ix_outbox_pending", nameof(Dead), OrderByType.Asc, nameof(Id), OrderByType.Asc, false)]
public sealed class OutboxMessage : EntityBaseTenantId
{
    /// <summary>事件契约标识。</summary>
    [SugarColumn(ColumnName = "event_type", Length = 96)]
    public string EventType { get; set; } = "";
    /// <summary>序列化事件内容。</summary>
    [SugarColumn(ColumnName = "payload", ColumnDataType = "text")]
    public string Payload { get; set; } = "";
    /// <summary>生成时间。</summary>
    [SugarColumn(ColumnName = "created_at")]
    public DateTime CreatedAt { get; set; }
    /// <summary>是否已进入死信。</summary>
    [SugarColumn(ColumnName = "dead")]
    public bool Dead { get; set; }
    /// <summary>失败次数。</summary>
    [SugarColumn(ColumnName = "attempts")]
    public int Attempts { get; set; }
}
