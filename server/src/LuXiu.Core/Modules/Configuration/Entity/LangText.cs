namespace LuXiu.Core;

/// <summary>按实体、字段和语种定位的译文。</summary>
[SugarTable("sys_lang_text")]
[SugarIndex("uq_sys_lang_text_key", nameof(TenantId), OrderByType.Asc, nameof(EntityName), OrderByType.Asc, nameof(EntityId), OrderByType.Asc, nameof(FieldName), OrderByType.Asc, nameof(LangCode), OrderByType.Asc, true)]
public sealed class LangText : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => (EntityName, EntityId, FieldName, LangCode);

    /// <summary>实体名称。</summary>
    [SugarColumn(ColumnName = "entity_name", Length = 96)]
    public string EntityName { get; set; } = "";
    /// <summary>翻译对象标识，错误码使用0。</summary>
    [SugarColumn(ColumnName = "entity_id")]
    public long EntityId { get; set; }
    /// <summary>翻译字段名，错误消息使用语义错误码。</summary>
    [SugarColumn(ColumnName = "field_name", Length = 128)]
    public string FieldName { get; set; } = "";
    /// <summary>目标语种编码。</summary>
    [SugarColumn(ColumnName = "lang_code", Length = 32)]
    public string LangCode { get; set; } = "";
    /// <summary>字段译文。</summary>
    [SugarColumn(ColumnName = "content", ColumnDataType = "text")]
    public string Content { get; set; } = "";
    /// <summary>当前请求语言的翻译对象名称，目标不存在或无法解析时为空。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? TargetLabel { get; internal set; }
}
