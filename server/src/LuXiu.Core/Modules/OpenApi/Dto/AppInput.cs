using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>开放应用的授权范围与限流配置。</summary>
/// <param name="Name">名称。</param>
/// <param name="AllowedScopes">应用获准访问的接口范围。</param>
/// <param name="RateLimitPerMin">每分钟请求次数上限。</param>
/// <param name="Status">状态。</param>
/// <param name="ExpireTime">到期时间。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="Grants">端点可访问组织，未提交时保留已有范围。</param>
public record AppInput(string Name, [Required] string[]? AllowedScopes = null, [Required] int? RateLimitPerMin = null, [Required] int? Status = null,
    DateTime? ExpireTime = null, int? Version = null, OpenGrant[]? Grants = null);

/// <summary>将端点数据范围限定为指定组织。</summary>
public record OpenGrant(string Code, long[]? OrgIds = null, long[]? TenantIds = null);
/// <summary>全局默认策略，影响新应用、密钥和请求。</summary>
public record OpenDefaultsInput([Required] int? RateLimitPerMin, [Required] int? KeyLifetimeDays, [Required] int? IdempotencyMinutes, [Required] int? RetryLimit, [Required] int? BatchLimit, int Version);
/// <summary>维护单个开放端点的策略。</summary>
public record EndpointUpdate([Required] bool? Enabled, [Required] bool? Maintenance, [property: System.Text.Json.Serialization.JsonRequired] int? RateLimitPerMin, string RecordMode, int Version);
/// <summary>创建并行密钥，可缩短有效期。</summary>
public record IssueKey(DateTimeOffset? ExpiresAt = null);
/// <summary>仅签发时包含明文。</summary>
public record IssuedKey(ApplicationKey Key, string AppSecret);
