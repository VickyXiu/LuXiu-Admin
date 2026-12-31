/// <summary>到期提醒的默认设置及企业实际送达记录。</summary>
[Route("api/v1/expiry-reminders")]
public sealed class ReminderSettingsController(ReminderSettingService preferences) : Api
{
    /// <summary>读取全局默认或本企业生效的提醒阈值与通知渠道。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<ReminderSettings> Read() => Send(preferences.Read());

    /// <summary>更新提醒阈值与通知渠道，指定企业的独立计划优先。</summary>
    [HttpPut, RequirePermission("settings.manage")]
    public Result<ReminderSettings> Save(ReminderSettings input) => Send(preferences.Save(input));

    /// <summary>当前接收域的到期通知投递明细。</summary>
    [HttpGet("deliveries"), RequirePermission("system.tenants.view", "system.tenants.manage", "settings.view", "settings.manage")]
    public Result<Page<ExpiryDelivery>> Deliveries([FromQuery] Query q) => Send(preferences.Deliveries(q));
}
