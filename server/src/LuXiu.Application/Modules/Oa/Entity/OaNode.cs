using System.Text.Json.Serialization;

namespace LuXiu.Application;

/// <summary>不可变的发布节点索引。</summary>
[SugarTable("oa_process_node")]
[SugarIndex("uq_oa_node_1", nameof(TenantId), OrderByType.Asc, nameof(ProcessVersionId), OrderByType.Asc, nameof(NodeKey), OrderByType.Asc, true)]
public sealed class OaNode : EntityBaseTenant
{
    /// <summary>所属流程版本。</summary>
    [SugarColumn(ColumnName = "process_version_id")]
    public long ProcessVersionId { get; set; }
    /// <summary>节点唯一键。</summary>
    [SugarColumn(ColumnName = "node_key", Length = 64)]
    public string NodeKey { get; set; } = "";
    /// <summary>节点名。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>节点类型。</summary>
    [SugarColumn(ColumnName = "node_type", Length = 24)]
    public string NodeType { get; set; } = "";
    /// <summary>分支网关键。</summary>
    [SugarColumn(ColumnName = "parent_key", Length = 64, IsNullable = true)]
    public string? ParentKey { get; set; }
    /// <summary>所在分支下标。</summary>
    [SugarColumn(ColumnName = "branch_index", IsNullable = true)]
    public int? BranchIndex { get; set; }
    /// <summary>同组顺序。</summary>
    [SugarColumn(ColumnName = "sort_no")]
    public int SortNo { get; set; }
    /// <summary>不含子树的节点配置。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "config_json", ColumnDataType = "longtext")]
    public string ConfigJson { get; set; } = "";
}
