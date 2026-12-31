namespace LuXiu.Core;

/// <summary>仅在宿主品牌不存在时解析首次初始化资料。身份、主键及安全状态由系统决定。</summary>
[SeedOrder(20)]
public sealed class SystemSeed(IConfiguration cfg) : IModuleSeed
{
    private readonly IConfigurationSection settings = cfg.GetSection("Bootstrap");

    /// <summary>创建宿主品牌、根组织及超管账号。</summary>
    public void Apply(Store main)
    {
        if (main.Rows<SystemBranding>().Any()) return;
        IWorkspace site = main.Add(new SystemBranding
        {
            Id = SeedId.For<SystemBranding>("system"),
            Title = Read("Title", value => Optional(value, 120)),
            ViceTitle = Read("ViceTitle", value => Optional(value, 180)),
            Watermark = Read("Watermark", value => Optional(value, 120))
        });
        var user = CreateAdmin(site, ParameterService.MinPassword(main, cfg));
        user.OrgId = main.Add(TenantService.CreateRoot(main, cfg, site)).Id;
        main.Add(user);
    }

    private T Read<T>(string key, Func<string?, T> validate)
    {
        try { return validate(settings[key]); }
        catch (Fault error)
        {
            throw new InvalidOperationException($"Invalid Bootstrap__{key} ({error.Code}).");
        }
    }

    private User CreateAdmin(IWorkspace tenant, int minimum)
    {
        var user = new User
        {
            Id = tenant.AdminUserId, TenantId = tenant.Id, AccountType = 999, SortNo = 0, Status = (int)CommonStatusEnum.Enabled,
            Account = Read("Account", value => Key(value)),
            RealName = Read("RealName", value => Required(value)),
            NickName = Read("NickName", value => Optional(value, 64)),
            Phone = Read("Phone", ProfileRules.Phone),
            Email = Read("Email", ProfileRules.Email),
            Avatar = Read("Avatar", value => Optional(value, 512)),
            Gender = Read<int?>("Gender", value => string.IsNullOrWhiteSpace(value) ? null :
                int.TryParse(value, out var gender) && gender is >= 0 and <= 2
                    ? gender : throw new Fault(ErrorCodes.UserGenderInvalid))
        };
        Read("Password", value => string.IsNullOrWhiteSpace(value)
            ? throw new Fault(ErrorCodes.FieldRequired)
            : Password(user, value, false, minimum));
        return user;
    }
}
