using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>存储服务连接和默认项设置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Provider">存储服务类型。</param>
/// <param name="Endpoint">服务端点。</param>
/// <param name="Bucket">存储桶名称。</param>
/// <param name="Region">存储区域。</param>
/// <param name="BasePath">存储基础路径。</param>
/// <param name="AccessKey">存储访问标识。</param>
/// <param name="SecretKey">存储访问密钥。</param>
/// <param name="IsDefault">是否为默认项。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
public record StorageInput(string Code, string Name, string Provider, string? Endpoint = null, string? Bucket = null,
    string? Region = null, string? BasePath = null, string? AccessKey = null, string? SecretKey = null,
    [Required] bool? IsDefault = null, [Required] int? Status = null, string? Remark = null, int? Version = null)
{
    /// <summary>远端存储是否启用路径访问模式。</summary>
    [Required] public bool? PathStyle { get; init; }
}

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
