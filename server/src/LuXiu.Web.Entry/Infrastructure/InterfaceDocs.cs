using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Swashbuckle.AspNetCore.Swagger;

/// <summary>将 MVC 授权元数据与同一版本的 Swagger 摘要关联。</summary>
public sealed class InterfaceDocs(ISwaggerProvider swagger, IApiDescriptionGroupCollectionProvider explorer, IConfiguration cfg) : IInterfaceDocs
{
    /// <summary>列出实际发布的 HTTP 操作。</summary>
    public InterfaceGroup[] Read(bool english)
    {
        var paths = swagger.GetSwagger("v1").Paths!;
        return explorer.ApiDescriptionGroups.Items.SelectMany(g => g.Items)
            .Where(a => paths.ContainsKey("/" + a.RelativePath))
            .GroupBy(a => a.ActionDescriptor.EndpointMetadata.OfType<ITagsMetadata>().LastOrDefault()?.Tags.FirstOrDefault()
                ?? a.ActionDescriptor.RouteValues["controller"] ?? cfg.RequiredText("Operations:InterfaceFallbackGroup"))
            .OrderBy(g => g.Key)
            .Select(g => new InterfaceGroup(g.Key, g.Select(a =>
            {
                var path = "/" + a.RelativePath;
                var summary = paths[path].Operations?.FirstOrDefault(o =>
                    o.Key.Method.Equals(a.HttpMethod, StringComparison.OrdinalIgnoreCase)).Value?.Summary;
                var metadata = a.ActionDescriptor.EndpointMetadata;
                var permissions = metadata.OfType<RequirePermissionAttribute>().SelectMany(p => p.Any)
                    .Concat(metadata.OfType<OpenScopeAttribute>().Select(p => p.Code)).Distinct().ToArray();
                var title = english ? InterfaceTitles.English(a.HttpMethod!, path) : summary ?? g.Key;
                return new InterfaceItem(a.HttpMethod!, path, title, permissions);
            }).ToArray())).ToArray();
    }
}
