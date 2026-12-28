namespace LuXiu.Core;

/// <summary>受租户过滤器约束的流水基类。</summary>
public abstract class EntityBaseTenantId : EntityBaseId, ITenantIdFilter
{
    /// <summary>租户标识。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
}
