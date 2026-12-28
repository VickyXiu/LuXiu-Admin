namespace LuXiu.Core;

/// <summary>已成功应用的数据库迁移记录。</summary>
[SugarTable("sys_schema_migration")]
[SugarIndex("uq_migration_scope_version", nameof(Scope), OrderByType.Asc, nameof(Version), OrderByType.Asc, true)]
public sealed class SchemaMigration : EntityBaseId
{
    /// <summary>版本号。</summary>
    [SugarColumn(ColumnName = "version", Length = 64)]
    public string Version { get; set; } = "";
    /// <summary>迁移名称。</summary>
    [SugarColumn(ColumnName = "name", Length = 160)]
    public string Name { get; set; } = "";
    /// <summary>主库或独立租户库。</summary>
    [SugarColumn(ColumnName = "scope", Length = 16)]
    public string Scope { get; set; } = "";
    /// <summary>迁移内容的SHA-256校验和。</summary>
    [SugarColumn(ColumnName = "checksum", Length = 64)]
    public string Checksum { get; set; } = "";
    /// <summary>应用时间。</summary>
    [SugarColumn(ColumnName = "applied_at")]
    public DateTime AppliedAt { get; set; }
    /// <summary>执行耗时毫秒数。</summary>
    [SugarColumn(ColumnName = "duration_ms")]
    public long DurationMs { get; set; }
}
