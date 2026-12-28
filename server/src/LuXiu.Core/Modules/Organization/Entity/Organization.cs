namespace LuXiu.Core;

/// <summary>租户组织及其上下级关系。</summary>
[SugarTable("sys_org")]
[SugarIndex("uq_sys_org_tenant_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Organization : EntityBaseTenant
{
    /// <summary>下级节点。</summary>
    [SugarColumn(IsIgnore = true)] public List<Organization> Children { get; set; } = [];
    /// <summary>上级节点标识。</summary>
    [SugarColumn(ColumnName = "parent_id")]
    public long ParentId { get; set; }
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>组织类型。</summary>
    [SugarColumn(ColumnName = "org_type", Length = 32)]
    public string OrgType { get; set; } = "";
    /// <summary>排序号。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
    /// <summary>组织联系资料。</summary>
    [SugarColumn(ColumnName = "leader_name", Length = 64, IsNullable = true)]
    public string? LeaderName { get; set; }
    /// <summary>关联的负责人账号。</summary>
    [SugarColumn(ColumnName = "leader_user_id", IsNullable = true)]
    public long? LeaderUserId { get; set; }
    /// <summary>组织联系资料。</summary>
    [SugarColumn(ColumnName = "phone", Length = 32, IsNullable = true)]
    public string? Phone { get; set; }
    /// <summary>组织联系资料。</summary>
    [SugarColumn(ColumnName = "email", Length = 128, IsNullable = true)]
    public string? Email { get; set; }
}
