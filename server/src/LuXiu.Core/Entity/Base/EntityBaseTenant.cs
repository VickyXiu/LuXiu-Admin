namespace LuXiu.Core;

/// <summary>受租户过滤器约束的业务实体基类。</summary>
public abstract class EntityBaseTenant : EntityBase, ITenantIdFilter
{
    /// <summary>租户标识。</summary>
    [SugarColumn(ColumnName = "tenant_id")]
    public long TenantId { get; set; }
}
