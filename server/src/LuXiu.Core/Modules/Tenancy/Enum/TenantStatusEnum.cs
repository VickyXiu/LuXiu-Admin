namespace LuXiu.Core;

/// <summary>租户启停状态。</summary>
[DictEnum("tenant_status")]
public enum TenantStatusEnum
{
    /// <summary>启用。</summary>
    [Option("1", "启用", "Enabled", "success")] Enabled = 1,
    /// <summary>停用。</summary>
    [Option("2", "停用", "Disabled", "danger")] Disabled = 2,
    /// <summary>已过期。</summary>
    [Option("3", "已过期", "Expired", "warning")] Expired = 3,
}
