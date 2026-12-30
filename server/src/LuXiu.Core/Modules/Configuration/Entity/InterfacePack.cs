namespace LuXiu.Core;

/// <summary>每种语言的界面词条草稿与稳定发布快照。</summary>
[SugarTable("sys_interface_pack")]
[SugarIndex("uq_language_pack", nameof(TenantId), OrderByType.Asc, nameof(LanguageId), OrderByType.Asc, true)]
public sealed class InterfacePack : EntityBaseTenant
{
    /// <summary>语种标识。</summary>
    [SugarColumn(ColumnName = "language_id")]
    public long LanguageId { get; set; }
    /// <summary>工作副本。</summary>
    [SugarColumn(ColumnName = "draft", ColumnDataType = "longtext")]
    public string Draft { get; set; } = "{}";
    /// <summary>线上快照。</summary>
    [SugarColumn(ColumnName = "published", ColumnDataType = "longtext")]
    public string Published { get; set; } = "{}";
    /// <summary>上次已合并的内置词条，仅用于升级时识别管理员改动。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    [SugarColumn(ColumnName = "seed_snapshot", ColumnDataType = "longtext", IsNullable = true)]
    public string? SeedSnapshot { get; set; }
}
