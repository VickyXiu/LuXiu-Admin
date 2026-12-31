using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>可供开放应用使用的端点定义。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Method">请求方法。</param>
/// <param name="Path">路径。</param>
/// <param name="Description">说明。</param>
/// <param name="Realm">所属域。</param>
/// <param name="Payload">请求处理模式。</param>
/// <param name="Permission">对应业务权限。</param>
/// <param name="English">英文说明。</param>
public record OpenEndpoint(string Code, string Method, string Path, string Description, string Realm, string Payload,
    string Permission, string English)
{
    /// <summary>当前生效的策略。</summary>
    public EndpointPolicy? Policy { get; init; }
    /// <summary>授权时能否指定组织。</summary>
    public bool SupportsDepartments => OpenCatalogSeed.SupportsDepartments(this);
    /// <summary>授权时能否指定目标企业。</summary>
    public bool SupportsTenants => OpenCatalogSeed.SupportsTenants(this);
}

/// <summary>全局默认策略，影响新应用、密钥和请求。</summary>
public record OpenDefaultsInput([Required] int? RateLimitPerMin, [Required] int? KeyLifetimeDays, [Required] int? IdempotencyMinutes, [Required] int? RetryLimit, [Required] int? BatchLimit, int Version);

/// <summary>维护单个开放端点的策略。</summary>
public record EndpointUpdate([Required] bool? Enabled, [Required] bool? Maintenance, [property: System.Text.Json.Serialization.JsonRequired] int? RateLimitPerMin, string RecordMode, int Version);
