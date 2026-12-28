namespace LuXiu.Core;

/// <summary>高德行政区划同步。三级到区县，默认四级到乡镇街道，可指定两位或六位省码。</summary>
public sealed record RegionSyncInput(int? MaxLevel = null, string[]? ProvinceCodes = null);

/// <summary>当前租户的同步进度。批次包括全国树及各二级区划，数量在事务提交后确认。</summary>
public sealed record RegionSyncStatus
{
    /// <summary>IDLE、RUNNING、SUCCEEDED 或 FAILED。</summary>
    public string Status { get; init; } = "IDLE";
    /// <summary>本次同步的最大层级。</summary>
    public int MaxLevel { get; init; }
    /// <summary>去重后的六位省码，空数组表示全国。</summary>
    public string[] ProvinceCodes { get; init; } = [];
    /// <summary>网络请求批次数，不含重试。</summary>
    public int TotalBatches { get; init; }
    /// <summary>已成功拉取的批次数。</summary>
    public int CompletedBatches { get; init; }
    /// <summary>百分比，提交成功后为 100。</summary>
    public int ProgressPercent { get; init; }
    /// <summary>新增数。</summary>
    public int CreatedCount { get; init; }
    /// <summary>更新数。</summary>
    public int UpdatedCount { get; init; }
    /// <summary>无须变更的记录数。</summary>
    public int UnchangedCount { get; init; }
    /// <summary>本次同步的唯一节点总数。</summary>
    public int TotalCount { get; init; }
    /// <summary>开始时间。</summary>
    public DateTime? StartedAt { get; init; }
    /// <summary>结束时间。</summary>
    public DateTime? FinishedAt { get; init; }
    /// <summary>失败时按请求语言返回的安全提示。</summary>
    public string? ErrorMessage { get; init; }
}
