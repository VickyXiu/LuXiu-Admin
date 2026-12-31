using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>与流转同事务落库的回调事件。每次投递都使用同一事件标识。</summary>
[SugarTable("oa_process_delivery")]
[SugarIndex("ix_oa_delivery_due", nameof(TenantId), OrderByType.Asc, nameof(NextAttemptAt), OrderByType.Asc, false)]
[SugarIndex("ix_oa_delivery_definition", nameof(TenantId), OrderByType.Asc, nameof(DefinitionId), OrderByType.Asc, nameof(Id), OrderByType.Asc, false)]
public sealed class OaDelivery : EntityBaseTenant
{
    /// <summary>流程标识。</summary>
    [SugarColumn(ColumnName = "definition_id")]
    public long DefinitionId { get; set; }
    /// <summary>配置所属的冻结版本。</summary>
    [SugarColumn(ColumnName = "process_version_id")]
    public long ProcessVersionId { get; set; }
    /// <summary>审批单标识。</summary>
    [SugarColumn(ColumnName = "instance_id")]
    public long InstanceId { get; set; }
    /// <summary>事件类型。</summary>
    [SugarColumn(ColumnName = "event_type", Length = 32)]
    public string EventType { get; set; } = "";
    /// <summary>关联节点。</summary>
    [SugarColumn(ColumnName = "node_key", Length = 64)]
    public string NodeKey { get; set; } = "";
    /// <summary>原始事件正文，仅供发送。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "payload", ColumnDataType = "text")]
    public string Payload { get; set; } = "";
    /// <summary>PENDING、SENDING、RETRY、DELIVERED 或 FAILED。</summary>
    [SugarColumn(ColumnName = "status", Length = 16)]
    public string Status { get; set; } = "";
    /// <summary>累计尝试次数。</summary>
    [SugarColumn(ColumnName = "attempts")]
    public int Attempts { get; set; }
    /// <summary>下次可投递时间，含发送租约过期时间。</summary>
    [SugarColumn(ColumnName = "next_attempt_at", IsNullable = true)]
    public DateTime? NextAttemptAt { get; set; }
    /// <summary>上次投递时间。</summary>
    [SugarColumn(ColumnName = "last_attempt_at", IsNullable = true)]
    public DateTime? LastAttemptAt { get; set; }
    /// <summary>最近一次的 HTTP 状态码或传输结果，不存储响应正文。</summary>
    [SugarColumn(ColumnName = "last_result", Length = 32, IsNullable = true)]
    public string? LastResult { get; set; }
    /// <summary>每次发送尝试的脱敏记录。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "history_json", ColumnDataType = "text", IsNullable = true)]
    public string? HistoryJson { get; set; }
    /// <summary>投递历史。</summary>
    [SugarColumn(IsIgnore = true)]
    public OaAttempt[] History => HistoryJson == null ? [] : OaFlowService.Read<OaAttempt[]>(HistoryJson);
}
