namespace LuXiu.Core;

/// <summary>按租户与组织限定的数据。</summary>
public abstract class EntityBaseTenantOrg : EntityBaseTenant
{
    /// <summary>业务归属组织。</summary>
    [SugarColumn(ColumnName = "org_id")]
    public long OrgId { get; set; }
}
