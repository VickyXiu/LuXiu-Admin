namespace LuXiu.Core;

/// <summary>仅在平台租户不存在时解析首次初始化资料。身份、主键及安全状态由系统决定。</summary>
public sealed class PlatformSeed(IConfigurationSection settings)
{
    private T Read<T>(string key, Func<string?, T> validate)
    {
        try { return validate(settings[key]); }
        catch (Fault error)
        {
            throw new InvalidOperationException($"Invalid Bootstrap__{key} ({error.Code}).");
        }
    }

    /// <summary>按租户资料的长度限制构造平台租户。</summary>
    public Tenant CreateTenant() => new()
    {
        Id = Store.Platform, TenantType = 1, Status = (int)CommonStatusEnum.Enabled, Code = "platform", AdminUserId = Store.Platform + 1,
        Name = Read("PlatformName", value => Required(value, 100)),
        Title = Read("PlatformTitle", value => Optional(value, 120)),
        ViceTitle = Read("PlatformViceTitle", value => Optional(value, 180)),
        Watermark = Read("PlatformWatermark", value => Optional(value, 120))
    };

    /// <summary>校验初始账号和资料，生成密码哈希。配置错误只提示键名和错误码。</summary>
    public User CreateAdmin(Tenant tenant, int minimum)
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
