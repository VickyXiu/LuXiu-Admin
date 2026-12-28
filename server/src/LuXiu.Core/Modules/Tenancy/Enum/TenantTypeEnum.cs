namespace LuXiu.Core;

/// <summary>租户数据隔离方式。</summary>
[DictEnum("tenant_type")]
public enum TenantTypeEnum
{
    /// <summary>共享库（ID）。</summary>
    [Option("1", "共享库（ID）", "Shared database (ID)", "primary")] ShareddatabaseId = 1,
    /// <summary>独立库（DB）。</summary>
    [Option("2", "独立库（DB）", "Dedicated database (DB)", "warning")] DedicateddatabaseDb = 2,
}
