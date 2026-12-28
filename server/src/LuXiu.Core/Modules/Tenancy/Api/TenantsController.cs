/// <summary>租户管理接口。</summary>
[Route("api/v1/tenants"), AllowCrossTenant]
public sealed partial class TenantsController(Database db, TenantExpiry expiry, RefreshTickets tickets, ManagementLists lists, Parameters parameters, TenantFeatures features, IEnumerable<IModuleSeed> modules, IConfiguration cfg) : Api
{
    private const string View = "platform.tenants.view";
    private const string Manage = "platform.tenants.manage";
    private Store Main => db.Main;

    /// <summary>分页筛选租户，按上海日历日计算到期分组。</summary>
    [HttpGet, RequirePermission(View, Manage)]
    public Result<Page<Tenant>> List([FromQuery] Query q, string? expiryBucket)
        => Send(lists.TenantRows(q, expiryBucket));

    /// <summary>查看租户配置与剩余天数。</summary>
    [HttpGet("{id:long}"), RequirePermission(View, Manage)]
    public Result<Tenant> Detail(long id) => Send(expiry.Describe(Main.Get<Tenant>(id)));

    /// <summary>创建租户和初始管理员。</summary>
    [HttpPost, RequirePermission(Manage)]
    public Result<Tenant> Create(TenantInput input) => Send(expiry.Describe(new TenantService(db, tickets, cfg).Create(input, parameters.PasswordLength, modules, t =>
    {
        features.Apply(t.Id, new FeatureInput(input.PackageId, input.GrantedMenuIds, Version: 0), true, true);
    })));

    /// <summary>编辑租户资料与数据库配置。</summary>
    [HttpPut("{id:long}"), RequirePermission(Manage)]
    public Result<Tenant> Update(long id, TenantInput input) => Send(expiry.Describe(new TenantService(db, tickets, cfg).Update(id, input)));

    /// <summary>校验版本后更新到期时间。</summary>
    [HttpPut("{id:long}/expire-time"), RequirePermission(Manage)]
    public Result<Tenant> Renew(long id, Renewal input)
    {
        TenantRules.Protect(id);
        if (input.Version == null || input.ExpireTime == null) throw new Fault(ErrorCodes.TenantRenewalInvalid);
        var tenant = Main.Get<Tenant>(id);
        bool wasEnabled = Enabled(tenant);
        TenantService.SetExpiry(tenant, input.ExpireTime.Value.UtcDateTime);
        return Send(expiry.Describe(new TenantService(db, tickets, cfg).Save(tenant, input.Version, wasEnabled)));
    }

    /// <summary>启用或停用租户。</summary>
    [HttpPut("{id:long}/status"), RequirePermission(Manage)]
    public Result<Tenant> SetStatus(long id, SetStatus input)
    {
        if (input.Status != 1) TenantRules.Protect(id);
        var tenant = Main.Get<Tenant>(id);
        bool wasEnabled = Enabled(tenant);
        tenant.Status = Status(input.Status);
        return Send(expiry.Describe(new TenantService(db, tickets, cfg).Save(tenant, input.Version, wasEnabled)));
    }

    /// <summary>删除非平台租户。</summary>
    [HttpDelete("{id:long}"), RequirePermission(Manage)]
    public Result<bool> Delete(long id)
    {
        new TenantService(db, tickets, cfg).Delete(id);
        return Done();
    }
    /// <summary>重置专用管理员密码并注销旧会话。</summary>
    [HttpPost("{id:long}/reset-admin-password"), RequirePermission(Manage)]
    public Result<AdminReset> ResetAdmin(long id)
    {
        TenantRules.Protect(id);
        var tenant = Main.Get<Tenant>(id);
        var store = db.For(tenant);
        var user = store.Get<User>(tenant.AdminUserId);
        if (user.AccountType != 888) throw Fault.Denied();
        var password = parameters.SetPassword(store, user, null, true)!;
        store.Atomic(() =>
        {
            AccountLocks.Reset(store, user.Id);
            return store.Save(user, user.Version);
        });
        tickets.Invalidate(user.Id);
        Response.Headers.CacheControl = "no-store";
        return Send(new AdminReset(user.Id, user.Account, password));
    }
    /// <summary>读取到期提醒计划。</summary>
    [HttpGet("{id:long}/expiry-plan"), RequirePermission(View, Manage)]
    public Result<ExpiryPlan> Plan(long id, [FromServices] ExpiryReminders reminders) => Send(reminders.Get(id));

    /// <summary>更新到期提醒计划。</summary>
    [HttpPut("{id:long}/expiry-plan"), RequirePermission(Manage)]
    public Result<ExpiryPlan> Plan(long id, ReminderInput input, [FromServices] ExpiryReminders reminders) => Send(reminders.Save(id, input));

    /// <summary>查询到期提醒入队记录。</summary>
    [HttpGet("{id:long}/expiry-deliveries"), RequirePermission(View, Manage)]
    public Result<Page<ExpiryDelivery>> Deliveries(long id, [FromQuery] Query query) =>
        Send(query.Read(Main.Rows<ExpiryDelivery>().Where(x => x.TenantId == id)));
}
