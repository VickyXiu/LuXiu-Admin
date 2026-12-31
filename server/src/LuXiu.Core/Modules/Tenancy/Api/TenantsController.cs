/// <summary>租户管理接口。</summary>
[Route("api/v1/tenants"), AllowCrossTenant]
public sealed partial class TenantsController(TenantExpiryService expiry, ManagementListService lists, TenantService tenants) : Api
{
    private const string View = "system.tenants.view";
    private const string Manage = "system.tenants.manage";

    /// <summary>分页筛选租户，按上海日历日计算到期分组。</summary>
    [HttpGet, RequirePermission(View, Manage)]
    public Result<Page<Tenant>> List([FromQuery] Query q, string? expiryBucket)
        => Send(lists.TenantRows(q, expiryBucket));

    /// <summary>查看租户配置与剩余天数。</summary>
    [HttpGet("{id:long}"), RequirePermission(View, Manage)]
    public Result<Tenant> Detail(long id) => Send(expiry.Describe(tenants.Get(id)));

    /// <summary>创建租户和初始管理员。</summary>
    [HttpPost, RequirePermission(Manage)]
    public Result<Tenant> Create(TenantInput input) => Send(expiry.Describe(tenants.Create(input)));

    /// <summary>编辑租户资料与数据库配置。</summary>
    [HttpPut("{id:long}"), RequirePermission(Manage)]
    public Result<Tenant> Update(long id, TenantInput input) => Send(expiry.Describe(tenants.Update(id, input)));

    /// <summary>校验版本后更新到期时间。</summary>
    [HttpPut("{id:long}/expire-time"), RequirePermission(Manage)]
    public Result<Tenant> Renew(long id, Renewal input) => Send(expiry.Describe(tenants.Renew(id, input)));

    /// <summary>启用或停用租户。</summary>
    [HttpPut("{id:long}/status"), RequirePermission(Manage)]
    public Result<Tenant> SetStatus(long id, SetStatus input) => Send(expiry.Describe(tenants.SetStatus(id, input)));

    /// <summary>删除企业租户。</summary>
    [HttpDelete("{id:long}"), RequirePermission(Manage)]
    public Result<bool> Delete(long id)
    {
        tenants.Delete(id);
        return Done();
    }
    /// <summary>重置专用管理员密码并注销旧会话。</summary>
    [HttpPost("{id:long}/reset-admin-password"), RequirePermission(Manage)]
    public Result<AdminReset> ResetAdmin(long id)
    {
        Response.Headers.CacheControl = "no-store";
        return Send(tenants.ResetAdmin(id));
    }
    /// <summary>读取到期提醒计划。</summary>
    [HttpGet("{id:long}/expiry-plan"), RequirePermission(View, Manage)]
    public Result<ExpiryPlan> Plan(long id, [FromServices] ExpiryReminderService reminders) => Send(reminders.Get(id));

    /// <summary>更新到期提醒计划。</summary>
    [HttpPut("{id:long}/expiry-plan"), RequirePermission(Manage)]
    public Result<ExpiryPlan> Plan(long id, ReminderInput input, [FromServices] ExpiryReminderService reminders) => Send(reminders.Save(id, input));

    /// <summary>查询到期提醒入队记录。</summary>
    [HttpGet("{id:long}/expiry-deliveries"), RequirePermission(View, Manage)]
    public Result<Page<ExpiryDelivery>> Deliveries(long id, [FromQuery] Query query) =>
        Send(tenants.Deliveries(id, query));
}
