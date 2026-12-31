namespace LuXiu.Core;

/// <summary>当前租户端点策略、初始额度及记录查询。</summary>
public sealed class OpenPolicyService(Database database)
{
    private Store Main => database.Context;
    /// <summary>申请新密钥和新应用时使用的默认策略。</summary>
    public OpenDefaults Defaults() => Main.Effective<OpenDefaults>().SingleOrDefault() ?? throw Fault.Missing();
    /// <summary>修改当前租户的默认策略。</summary>
    public OpenDefaults Update(OpenDefaultsInput input)
    {
        if (input.RateLimitPerMin < 1 || Present(input.KeyLifetimeDays) is < 1 or > 3650 ||
            Present(input.IdempotencyMinutes) is < 1 or > 10080 || Present(input.RetryLimit) is < 0 or > 10 || Present(input.BatchLimit) is < 1 or > 100)
            throw new Fault(ErrorCodes.OpenPolicyInvalid);
        var row = Defaults();
        row.RateLimitPerMin = Present(input.RateLimitPerMin);
        row.KeyLifetimeDays = Present(input.KeyLifetimeDays);
        row.IdempotencyMinutes = Present(input.IdempotencyMinutes);
        row.RetryLimit = Present(input.RetryLimit);
        row.BatchLimit = Present(input.BatchLimit);
        return Main.SaveSetting(row, input.Version);
    }
    /// <summary>读取当前租户策略。</summary>
    public List<EndpointPolicy> Policies()
    {
        var policies = Main.Effective<EndpointPolicy>().OrderBy(x => x.Code).ToList();
        if (Main.Owner != Store.System) policies.RemoveAll(p => !OpenCatalogSeed.IsTenantEndpoint(p.Code));
        return policies;
    }
    /// <summary>维护单个端点的开关和记录模式。</summary>
    public EndpointPolicy Update(string code, EndpointUpdate input)
    {
        if (Main.Owner != Store.System && !OpenCatalogSeed.IsTenantEndpoint(code)) throw Fault.Denied();
        if (input.RateLimitPerMin < 1 || input.RecordMode is not ("SUMMARY" or "METADATA"))
            throw new Fault(ErrorCodes.OpenPolicyInvalid);
        var row = Main.Effective<EndpointPolicy>(p => p.Code == code).SingleOrDefault() ?? throw Fault.Missing();
        row.Enabled = Present(input.Enabled);
        row.Maintenance = Present(input.Maintenance);
        row.RecordMode = input.RecordMode;
        row.RateLimitPerMin = input.RateLimitPerMin;
        return Main.SaveSetting(row, input.Version);
    }

    /// <summary>移除企业开放策略覆盖。</summary>
    public EndpointPolicy Reset(string code)
    {
        if (!OpenCatalogSeed.IsTenantEndpoint(code)) throw Fault.Denied();
        Main.Reset(Main.Effective<EndpointPolicy>(p => p.Code == code).SingleOrDefault() ?? throw Fault.Missing());
        return Main.Effective<EndpointPolicy>(p => p.Code == code).Single();
    }

    /// <summary>恢复全局开放应用默认设置。</summary>
    public OpenDefaults ResetDefaults()
    {
        Main.Reset(Defaults());
        return Defaults();
    }
}
