/// <summary>企业通知规则及渠道试投递接口。</summary>
[Route("api/v1/notification-rules")]
public sealed class NotificationRulesController(NotificationRules rules) : Api
{
    /// <summary>查询当前租户各业务的通知规则。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<NotificationRuleView[]> List() => Send(rules.List());

    /// <summary>按业务类型更新通知渠道、工作时段和催办配置。</summary>
    [HttpPut("{businessType}"), RequirePermission("settings.manage")]
    public Result<NotificationRule> Save(string businessType, RuleInput input) => Send(rules.Save(businessType, input));

    /// <summary>使用当前账号试投递已保存的渠道。</summary>
    [HttpPost("{businessType}/test"), RequirePermission("settings.manage")]
    public async Task<Result<DeliveryTest>> Test(string businessType, CancellationToken cancellation) =>
        Send(await rules.Test(businessType, cancellation));
}
