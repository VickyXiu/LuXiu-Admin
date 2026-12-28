namespace LuXiu.Core;

/// <summary>每个调度进程最后一次上报的实例状态。</summary>
[SugarTable("sys_instance_pulse")]
[SugarIndex("uq_instance_pulse", nameof(NodeId), OrderByType.Asc, true)]
public sealed class InstancePulse : EntityBaseId
{
    /// <summary>最近心跳时间。</summary>
    [SugarColumn(ColumnName = "updated_at")]
    public DateTime UpdatedAt { get; set; }
    /// <summary>主机与进程标识。</summary>
    [SugarColumn(ColumnName = "node_id", Length = 128)]
    public string NodeId { get; set; } = "";
    /// <summary>最近一次采集的性能摘要。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "metrics", ColumnDataType = "longtext")]
    public string Metrics { get; set; } = "";
}
