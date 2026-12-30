using System.Reflection;

namespace LuXiu.Application;

/// <summary>从两个产品程序集发现数据模型，独立库只承载带租户过滤的实体。</summary>
internal sealed class EntitySchemaPlan : ISchemaPlan
{
    internal static readonly Assembly[] Assemblies = [typeof(Store).Assembly, typeof(EntitySchemaPlan).Assembly];
    private static readonly Type[] Models = Assemblies.SelectMany(a => a.GetTypes())
        .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsDefined(typeof(SugarTable), false))
        .OrderBy(t => t.FullName, StringComparer.Ordinal).ToArray();
    private static readonly Type[] Business = Models.Where(typeof(ITenantIdFilter).IsAssignableFrom).ToArray();

    /// <inheritdoc/>
    public IEnumerable<Type> ExpectedTables(bool main) => main ? Models : Business;
}
