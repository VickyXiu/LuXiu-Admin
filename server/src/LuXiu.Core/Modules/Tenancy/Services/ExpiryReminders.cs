using System.Linq.Expressions;

namespace LuXiu.Core;

/// <summary>提醒计划设置。</summary>
public record ReminderInput(int[] Days, string Channel, string PlatformChannel, int Version);

/// <summary>到期提醒入队。</summary>
public interface IExpiryQueue
{
    /// <summary>按提醒批次写入接收域。已入队返回真，未配置可用渠道或无接收人时返回假。</summary>
    bool Enqueue(Store store, Tenant tenant, ExpiryDelivery delivery);
}

/// <summary>到期结算与提醒调度。</summary>
public sealed class ExpiryReminders(Database db, IConfiguration cfg, TimeProvider clock, IExpiryQueue queue)
{
    private Store Main => db.Main;

    /// <summary>先按接收域或到期企业筛选分页，再解析当页到期企业的名称。</summary>
    internal static Page<ExpiryDelivery> Deliveries(Store main, Query query, Expression<Func<ExpiryDelivery, bool>> scope)
    {
        var page = query.Read(main.Rows<ExpiryDelivery>().Where(scope));
        var names = TenantService.Names(main, page.Items.Select(d => d.TenantId));
        foreach (var delivery in page.Items) delivery.TenantName = names.GetValueOrDefault(delivery.TenantId);
        return page;
    }

    private static int[] Check(ReminderInput input)
    {
        if (input.Days is not { Length: > 0 } || input.Days.Any(x => x is < 1 or > 36500)
            || input.Channel is not ("BOTH" or "EMAIL" or "IN_APP") || input.PlatformChannel is not ("BOTH" or "EMAIL" or "IN_APP"))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "reminderPlan"));
        return input.Days.Distinct().OrderDescending().ToArray();
    }

    /// <summary>读取指定企业计划。</summary>
    public ExpiryPlan Get(long id)
    {
        TenantRules.Protect(id);
        Main.Get<Tenant>(id);
        var saved = Main.Rows<ExpiryPlan>().First(x => x.TenantId == id);
        if (saved != null) return saved;
        var local = db.For(Main.Get<Tenant>(id));
        var channel = Parameters.Resolve(Main, cfg, local, "tenant.expiry_reminder_channel");
        var platformChannel = Parameters.Resolve(Main, cfg, null, "tenant.expiry_reminder_channel");
        var days = Parameters.Resolve(Main, cfg, local, "tenant.expiry_reminder_days").Split(',').Select(s => int.TryParse(s, out var n) ? n : 0).ToArray();
        return new() { TenantId = id, Days = Check(new(days, channel, channel, 0)), Channel = channel, PlatformChannel = platformChannel };
    }

    /// <summary>按版本更新提醒计划。</summary>
    public ExpiryPlan Save(long id, ReminderInput input) => Main.Atomic(() =>
    {
        Main.Db.Updateable<Tenant>().SetColumns(t => t.Version == t.Version).Where(t => t.Id == id).ExecuteCommand();
        TenantRules.Protect(id);
        Main.Get<Tenant>(id);
        var plan = Main.Rows<ExpiryPlan>().First(p => p.TenantId == id) ?? new ExpiryPlan { TenantId = id };
        if (plan.Version != input.Version) throw Fault.Conflict();
        plan.Days = Check(input);
        plan.Channel = input.Channel;
        plan.PlatformChannel = input.PlatformChannel;
        return plan.Id == 0 ? Main.Add(plan) : Main.Save(plan, input.Version);
    });

    /// <summary>结算过期状态并按计划入队。</summary>
    public int Run(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        int count = 0;
        var platform = Main.Get<Tenant>(Store.Platform);
        foreach (var customer in Main.Rows<Tenant>().Where(t => t.Id != Store.Platform && t.Status == 1 && t.ExpireTime != null).ToList())
        {
            ct.ThrowIfCancellationRequested();
            var deadline = customer.ExpireTime!.Value;
            if (deadline <= now)
            {
                if (customer.ExpiredAt != deadline)
                {
                    customer.ExpiredAt = deadline;
                    Main.Save(customer, customer.Version);
                }
                continue;
            }
            var plan = Get(customer.Id);
            foreach (var days in plan.Days.Where(d => (deadline - now).TotalDays <= d))
            foreach (var target in new[] { platform, customer })
            {
                var key = $"{customer.Id}:{deadline.Ticks}:{days}:{target.Id}";
                var delivery = Main.Rows<ExpiryDelivery>().First(x => x.EventKey == key);
                if (delivery?.QueuedAt != null) continue;
                delivery ??= Main.Add(new ExpiryDelivery { TenantId = customer.Id, RecipientTenantId = target.Id,
                    Deadline = deadline, Days = days, Channel = target.IsPlatform ? plan.PlatformChannel : plan.Channel, EventKey = key });
                if (!queue.Enqueue(db.For(target), customer, delivery)) continue;
                delivery.QueuedAt = now;
                Main.Save(delivery, delivery.Version);
                count++;
            }
        }
        return count;
    }
}
