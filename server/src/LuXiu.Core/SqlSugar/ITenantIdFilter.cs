namespace LuXiu.Core;

/// <summary>支持按当前租户筛选的实体。</summary>
public interface ITenantIdFilter
{
    /// <summary>租户标识。</summary>
    long TenantId { get; set; }
}
