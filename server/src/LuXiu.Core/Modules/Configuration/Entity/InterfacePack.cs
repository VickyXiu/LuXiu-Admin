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

    /// <summary>企业已发布增量的版本号。</summary>
    [SugarColumn(ColumnName = "publications")]
    public int Publications { get; set; }

    /// <summary>仅宿主内置包使用，保留管理员相对当前源文件的草稿变更。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "draft_edits", ColumnDataType = "longtext", IsNullable = true)]
    public string? DraftEdits { get; set; }

    /// <summary>仅宿主内置包使用，保留管理员已发布变更。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "published_edits", ColumnDataType = "longtext", IsNullable = true)]
    public string? PublishedEdits { get; set; }
}
