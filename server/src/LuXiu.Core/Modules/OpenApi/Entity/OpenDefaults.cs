namespace LuXiu.Core;

/// <summary>全局开放应用初始策略。</summary>
[SugarTable("sys_open_api_defaults")]
[SugarIndex("uq_opendefaults_tenant", nameof(TenantId), OrderByType.Asc, true)]
public sealed class OpenDefaults : BaselineEntry
{
    /// <inheritdoc/>
    public override object SettingKey() => nameof(OpenDefaults);

    /// <summary>每分钟调用额度。</summary>
    [SugarColumn(ColumnName = "rate_limit_per_min")]
    public int RateLimitPerMin { get; set; }
    /// <summary>新密钥有效天数。</summary>
    [SugarColumn(ColumnName = "key_lifetime_days")]
    public int KeyLifetimeDays { get; set; }
    /// <summary>幂等保留分钟数。</summary>
    [SugarColumn(ColumnName = "idempotency_minutes")]
    public int IdempotencyMinutes { get; set; }
    /// <summary>失败后最多重试次数。</summary>
    [SugarColumn(ColumnName = "retry_limit")]
    public int RetryLimit { get; set; }
    /// <summary>批量提交上限。</summary>
    [SugarColumn(ColumnName = "batch_limit")]
    public int BatchLimit { get; set; }
}
