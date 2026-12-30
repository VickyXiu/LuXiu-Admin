/// <summary>到期提醒的默认设置及企业实际送达记录。</summary>
[Route("api/v1/expiry-reminders")]
public sealed class ReminderSettingsController(Database db, Access access, Parameters parameters) : Api
{
    private const string Days = "tenant.expiry_reminder_days", Channel = "tenant.expiry_reminder_channel";
    private ReminderSettings Current()
    {
        var plan = access.Platform ? null : db.Main.Rows<ExpiryPlan>().First(x => x.TenantId == access.Tenant.Id);
        string Read(string code) => parameters.Policy(code);
        return new(plan?.Days ?? Read(Days).Split(',').Select(int.Parse).ToArray(), plan?.Channel ?? Read(Channel),
            plan != null);
    }
    /// <summary>读取平台默认或本企业生效的提醒阈值与通知渠道。</summary>
    [HttpGet, RequirePermission("settings.view", "settings.manage")]
    public Result<ReminderSettings> Read() => Send(Current());
    /// <summary>更新提醒阈值与通知渠道，指定企业的独立计划优先。</summary>
    [HttpPut, RequirePermission("settings.manage")]
    public Result<ReminderSettings> Save(ReminderSettings input)
    {
        if (Current().ExplicitPlan) throw Fault.Conflict();
        if (input.Days.Length == 0 || input.Days.Any(d => d is < 1 or > 36500)) throw new Fault(ErrorCodes.ParameterInvalid);
        var days = string.Join(",", input.Days.Distinct().OrderDescending());
        access.Current.Atomic(() =>
        {
            foreach (var (code, value) in new[] { (Days, days), (Channel, input.Channel) })
                parameters.Override(code, new OverrideValue(value));
            return true;
        });
        return Send(Current());
    }
    /// <summary>当前接收域的到期通知投递明细。</summary>
    [HttpGet("deliveries"), RequirePermission("platform.tenants.view", "platform.tenants.manage", "settings.view", "settings.manage")]
    public Result<Page<ExpiryDelivery>> Deliveries([FromQuery] Query q)
    {
        q.SortOrder ??= "desc";
        var recipient = access.Tenant.Id;
        return Send(ExpiryReminders.Deliveries(db.Main, q,
            x => x.RecipientTenantId == recipient && (recipient == Store.Platform || x.TenantId == recipient)));
    }
}
