namespace LuXiu.Core;

/// <summary>平台已导入的物理表与生成方案。</summary>
[SugarTable("sys_gen_table")]
[SugarIndex("uq_gen_table", nameof(TenantId), OrderByType.Asc, nameof(TableName), OrderByType.Asc, true)]
public sealed class GeneratorTable : EntityBaseTenant
{
    /// <summary>物理表名。</summary>
    [SugarColumn(ColumnName = "table_name", Length = 128)]
    public string TableName { get; set; } = "";
    /// <summary>关联明细表。</summary>
    [SugarColumn(ColumnName = "sub_table_name", Length = 128, IsNullable = true)]
    public string? SubTableName { get; set; }
    /// <summary>生成选项及有序列配置。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(ColumnName = "definition", ColumnDataType = "longtext")]
    public string Definition { get; set; } = "";
    /// <summary>编辑时回填的生成配置。</summary>
    [SugarColumn(IsIgnore = true)] public CodegenInput Config => JsonSerializer.Deserialize<CodegenInput>(Definition)!;
}
