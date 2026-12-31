namespace LuXiu.Application;

/// <summary>对全部可配置业务播种全局规则，企业开户时不复制规则和回调凭据。</summary>
[SeedOrder(100)]
public sealed class NotificationSeed(IConfiguration cfg) : ISqlSugarEntitySeedData<NotificationRule>
{
    /// <inheritdoc/>
    public IEnumerable<NotificationRule> HasData() =>
        NotificationPolicy.Types.Select(kind => NotificationRuleService.Initial(cfg, Store.System, kind));
}
