namespace LuXiu.Core;

/// <summary>存储可用性检查结果。</summary>
/// <param name="Reachable">存储是否可用。</param>
/// <param name="Provider">存储服务类型。</param>
/// <param name="Detail">详细说明。</param>
/// <param name="CheckedAt">检查时间。</param>
public record StorageProbe(bool Reachable, string Provider, string Detail, DateTime CheckedAt)
{
    /// <summary>耗时（毫秒）。</summary>
    public long LatencyMs { get; init; }
    /// <summary>相对目录。</summary>
    public string? BasePath { get; init; }
    /// <summary>服务地址。</summary>
    public string? Endpoint { get; init; }
    /// <summary>存储桶。</summary>
    public string? Bucket { get; init; }
    /// <summary>区域。</summary>
    public string? Region { get; init; }
    /// <summary>存储桶访问模式。</summary>
    public bool PathStyle { get; init; }
}
