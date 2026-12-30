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
    public bool SupportsDepartments => OpenCatalog.SupportsDepartments(this);
    /// <summary>授权时能否指定目标企业。</summary>
    public bool SupportsTenants => OpenCatalog.SupportsTenants(this);
}
