namespace LuXiu.Core;

/// <summary>按租户独立同步的行政区划。</summary>
[SugarTable("sys_region")]
[SugarIndex("uq_sys_region_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
[SugarIndex("ix_sys_region_parent", nameof(ParentId), OrderByType.Asc, nameof(SortNo), OrderByType.Asc)]
public sealed class Region : EntityBaseTenant
{
    /// <summary>上级区划，零为顶级。</summary>
    [SugarColumn(ColumnName = "parent_id", DefaultValue = "0")] public long ParentId { get; set; }
    /// <summary>行政区划编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 32)] public string Code { get; set; } = "";
    /// <summary>全称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)] public string Name { get; set; } = "";
    /// <summary>简称。</summary>
    [SugarColumn(ColumnName = "short_name", Length = 64)] public string ShortName { get; set; } = "";
    /// <summary>1 省级、2 地市、3 区县、4 乡镇街道，无区县时街道直接挂在市下。</summary>
    [SugarColumn(ColumnName = "level")] public int Level { get; set; }
    /// <summary>同级排序。</summary>
    [SugarColumn(ColumnName = "sort_no")] public int SortNo { get; set; }
    /// <summary>启用状态。</summary>
    [SugarColumn(ColumnName = "status")] public int Status { get; set; } = 1;
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 255)] public string Remark { get; set; } = "";
    /// <summary>是否存在可展开的下级。</summary>
    [SugarColumn(IsIgnore = true)] public bool HasChildren { get; set; }
    /// <summary>详情中的完整区划路径，包含当前区划。</summary>
    [SugarColumn(IsIgnore = true)] public RegionNode[] Ancestors { get; set; } = [];
}

/// <summary>级联回显节点。</summary>
public record RegionNode(long Id, long ParentId, string Code, string Name, int Level);
