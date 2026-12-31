namespace LuXiu.Core;

/// <summary>按开放端点控制可用性和采集方式。</summary>
[SugarTable("sys_open_api_endpoint")]
[SugarIndex("uq_open_endpoint", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class EndpointPolicy : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => Code;
    /// <inheritdoc/>
    public override bool Shared() => OpenCatalogSeed.IsTenantEndpoint(Code);

    /// <summary>端点范围。</summary>
    [SugarColumn(ColumnName = "code", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>允许调用。</summary>
    [SugarColumn(ColumnName = "enabled")]
    public bool Enabled { get; set; }
    /// <summary>维护模式。</summary>
    [SugarColumn(ColumnName = "maintenance")]
    public bool Maintenance { get; set; }
    /// <summary>单应用端点每分钟额度。</summary>
    [SugarColumn(ColumnName = "rate_limit_per_min", IsNullable = true)]
    public int? RateLimitPerMin { get; set; }
    /// <summary>记录模式。</summary>
    [SugarColumn(ColumnName = "record_mode", Length = 16)]
    public string RecordMode { get; set; } = "";
}
