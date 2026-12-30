namespace LuXiu.Core;

/// <summary>字典类型与租户可维护标记。</summary>
[SugarTable("sys_dict_type")]
[SugarIndex("uq_dict_owner_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class DictType : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => SysFlag == "Y";

    /// <summary>是否为枚举映射的只读项。</summary>
    [SugarColumn(IsIgnore = true)] public bool IsEnum => Dictionaries.Enums.ContainsKey(Code);
    /// <summary>字典项归属，SYSTEM为公共项，TENANT为租户项。</summary>
    [SugarColumn(IsIgnore = true)] public string OwnerScope => TenantId == Store.System ? "SYSTEM" : "TENANT";
    /// <summary>业务编码。</summary>
    [SugarColumn(ColumnName = "code", Length = 64)]
    public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>是否为系统保护项，取值为Y或N。</summary>
    [SugarColumn(ColumnName = "sys_flag", Length = 1)]
    public string SysFlag { get; set; } = "N";
    /// <summary>租户是否可用，取值为Y或N。</summary>
    [SugarColumn(ColumnName = "is_tenant", Length = 1)]
    public string IsTenant { get; set; } = "Y";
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
