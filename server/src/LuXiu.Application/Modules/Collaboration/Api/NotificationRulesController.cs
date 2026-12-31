/// <summary>全局通知规则、企业覆盖及渠道试投递接口。</summary>
[Route("api/v1/notification-rules")]
public sealed class NotificationRulesController(NotificationRuleService rules) : Api
{
    /// <summary>查询当前租户各业务的通知规则。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<NotificationRuleView[]> List() => Send(rules.List());

    /// <summary>按业务类型更新通知渠道、工作时段和催办配置。</summary>
    [HttpPut("{businessType}"), RequirePermission("settings.manage")]
    public Result<NotificationRuleView> Save(string businessType, RuleInput input) => Send(rules.Save(businessType, input));

    /// <summary>恢复全局通知规则。</summary>
    /// <remarks>删除当前企业的规则覆盖，返回最新全局配置。企业不会继承宿主的 Webhook 地址或开关。</remarks>
    /// <param name="businessType">通知规则列表中的业务类型。</param>
    /// <returns>恢复后的生效规则，不含宿主回调地址和开关。</returns>
    [HttpPost("{businessType}/reset"), RequirePermission("settings.manage")]
    public Result<NotificationRuleView> Reset(string businessType) => Send(rules.Reset(businessType));

    /// <summary>使用当前账号试投递已保存的渠道。</summary>
    [HttpPost("{businessType}/test"), RequirePermission("settings.manage")]
    public async Task<Result<DeliveryTest>> Test(string businessType, CancellationToken cancellation) =>
        Send(await rules.Test(businessType, cancellation));
}
