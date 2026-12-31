namespace LuXiu.Core;

/// <summary>查询企业送达记录，按显式提醒计划或默认参数维护提醒设置。</summary>
public sealed class ReminderSettingService(Database db, Access access, ParameterService parameters)
{
    private const string Days = "tenant.expiry_reminder_days", Channel = "tenant.expiry_reminder_channel";
    private ReminderSettings Current()
    {
        var plan = access.IsSystem ? null : db.Main.Rows<ExpiryPlan>().First(x => x.TenantId == access.Tenant.Id);
        string Read(string code) => parameters.Policy(code);
        return new(plan?.Days ?? Read(Days).Split(',').Select(int.Parse).ToArray(), plan?.Channel ?? Read(Channel),
            plan != null);
    }
    /// <summary>读取全局默认或本企业生效的提醒阈值与通知渠道。</summary>
    public ReminderSettings Read() => Current();
    /// <summary>更新提醒阈值与通知渠道，指定企业的独立计划优先。</summary>
    public ReminderSettings Save(ReminderSettings input)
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
        return Current();
    }
    /// <summary>当前接收域的到期通知投递明细。</summary>
    public Page<ExpiryDelivery> Deliveries(Query q)
    {
        q.SortOrder ??= "desc";
        var recipient = access.Tenant.Id;
        return ExpiryReminderService.Deliveries(db.Main, q,
            x => x.RecipientTenantId == recipient && (recipient == Store.System || x.TenantId == recipient));
    }
}
