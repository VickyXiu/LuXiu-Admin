/// <summary>声明访问接口所需的任一权限。</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequirePermissionAttribute(params string[] any) : Attribute
{
    /// <summary>满足任意一项即可访问的权限。</summary>
    public string[] Any => any;
}

/// <summary>标记支持跨租户操作的接口。</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowCrossTenantAttribute : Attribute;
