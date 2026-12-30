namespace LuXiu.Core;

/// <summary>公共与租户字典项的共有字段。</summary>
[SugarTable("sys_dict_data")]
[SugarIndex("uq_sys_dict_data_type_value", nameof(TenantId), OrderByType.Asc, nameof(DictTypeId), OrderByType.Asc, nameof(Value), OrderByType.Asc, true)]
public sealed class DictItem : BaselineEntry, IDefaultOption
{
    long IDefaultOption.DefaultGroup => DictTypeId;

    /// <inheritdoc/>
    public override object SettingKey() => (DictTypeId, Value);

    /// <summary>复制字典项字段。</summary>
    public DictItem Copy() => (DictItem)MemberwiseClone();
    /// <summary>字典类型编码。</summary>
    [SugarColumn(IsIgnore = true)] public string TypeCode { get; set; } = "";
    /// <summary>是否为系统保护项，取值为Y或N。</summary>
    [SugarColumn(IsIgnore = true)] public string SysFlag { get; set; } = "N";
    /// <summary>租户是否可用，取值为Y或N。</summary>
    [SugarColumn(IsIgnore = true)] public string IsTenant { get; set; } = "N";
    /// <summary>是否为枚举映射的只读项。</summary>
    [SugarColumn(IsIgnore = true)] public bool IsEnum => Dictionaries.Enums.ContainsKey(TypeCode);
    /// <summary>字典项归属，SYSTEM为公共项，TENANT为租户项。</summary>
    [SugarColumn(IsIgnore = true)] public string OwnerScope => TenantId != Store.System ? "TENANT" : "SYSTEM";
    /// <summary>字典来源，取值为ENUM、SYSTEM或TENANT。</summary>
    [SugarColumn(IsIgnore = true)] public string Source => IsEnum ? "ENUM" : OwnerScope;
    /// <summary>所属字典类型标识。</summary>
    [SugarColumn(ColumnName = "dict_type_id")]
    public long DictTypeId { get; set; }
    /// <summary>显示标签。</summary>
    [SugarColumn(ColumnName = "label", Length = 128)]
    public string Label { get; set; } = "";
    /// <summary>值。</summary>
    [SugarColumn(ColumnName = "value", Length = 128)]
    public string Value { get; set; } = "";
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>标签类型。</summary>
    [SugarColumn(ColumnName = "tag_type", Length = 32)]
    public string TagType { get; set; } = "";
    /// <summary>显示样式设置。</summary>
    [SugarColumn(ColumnName = "style_setting", Length = 500)]
    public string StyleSetting { get; set; } = "";
    /// <summary>样式类名。</summary>
    [SugarColumn(ColumnName = "class_setting", Length = 128)]
    public string ClassSetting { get; set; } = "";
    /// <summary>扩展数据的JSON字符串。</summary>
    [SugarColumn(ColumnName = "ext_data", Length = 4096)]
    public string ExtData { get; set; } = "";
    /// <summary>是否为默认项。</summary>
    [SugarColumn(ColumnName = "is_default")]
    public bool IsDefault { get; set; }
    /// <summary>排序号。</summary>
    [SugarColumn(ColumnName = "order_no")]
    public int OrderNo { get; set; }
    /// <summary>状态。</summary>
    [SugarColumn(ColumnName = "status")]
    public int Status { get; set; }
    /// <summary>备注。</summary>
    [SugarColumn(ColumnName = "remark", Length = 500)]
    public string Remark { get; set; } = "";
}
