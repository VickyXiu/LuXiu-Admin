using System.ComponentModel.DataAnnotations;

/// <summary>使用登录账号或邮箱自动识别归属，统一入口无需指定企业。</summary>
/// <param name="Account">登录账号或邮箱。</param>
/// <param name="Password">登录密码。</param>
/// <param name="TenantId">可选的指定企业，仅可收窄查找范围。</param>
/// <param name="CaptchaId">一次性验证码标识。</param>
/// <param name="CaptchaCode">ALTCHA 离线校验签发的通行码、动态图形字符或算术结果。</param>
public record LoginRequest(string Account, string Password, long? TenantId = null, string? CaptchaId = null, string? CaptchaCode = null)
{
    /// <summary>可选的指定企业编码，绑定域名优先。</summary>
    public string? TenantCode { get; init; }
    /// <summary>外部验证响应。</summary>
    public string? ChallengeResponse { get; init; }
}

/// <summary>已验密的候选归属。宿主标识为 0。</summary>
/// <param name="TenantId">已通过验证的归属标识。</param>
/// <param name="Code">企业编码，宿主为空字符串。</param>
/// <param name="Name">企业名称或宿主站点标题。</param>
public sealed record SignInChoice([Required] long TenantId, [Required(AllowEmptyStrings = true)] string Code,
    [Required(AllowEmptyStrings = true)] string Name);

/// <summary>选择本次已验密的归属，凭证有效期 120 秒，仅能使用一次。</summary>
public sealed record SelectTenantRequest([Required] string SelectionToken, [Required] long? TenantId);

/// <summary>登录结果。仅完成全部验证后才包含正式会话与用户资料。</summary>
public sealed record SignInResult
{
    /// <summary>需要选择已通过密码校验的账号归属。</summary>
    [Required]
    public bool RequiresTenantSelection { get; init; }
    /// <summary>绑定当前客户端的单次选企凭证，有效期 120 秒。</summary>
    public string? SelectionToken { get; init; }
    /// <summary>仅返回已验密的归属选项。</summary>
    public SignInChoice[]? TenantChoices { get; init; }
    /// <summary>需要验证动态口令。</summary>
    [Required]
    public bool RequiresTwoFactor { get; init; }
    /// <summary>绑定当前客户端的单次动态口令验证凭证，有效期 120 秒。</summary>
    public string? TwoFactorToken { get; init; }
    /// <summary>签发的访问令牌。</summary>
    public string? AccessToken { get; init; }
    /// <summary>签发的刷新令牌。</summary>
    public string? RefreshToken { get; init; }
    /// <summary>访问令牌有效秒数。</summary>
    public int? ExpiresIn { get; init; }
    /// <summary>刷新令牌有效秒数。</summary>
    public int? RefreshExpiresIn { get; init; }
    /// <summary>已登录的用户资料。</summary>
    public MeInfo? User { get; init; }

    internal static SignInResult Signed(LoginResult result) => new()
    {
        AccessToken = result.AccessToken, RefreshToken = result.RefreshToken, ExpiresIn = result.ExpiresIn,
        RefreshExpiresIn = result.RefreshExpiresIn, User = result.User
    };
}

/// <summary>目标租户选择。</summary>
/// <param name="TenantId">租户标识。</param>
public record SwitchRequest(long TenantId);

/// <summary>工位锁屏复核请求，仅校验原始登录账号的本地密码。</summary>
public record VerifyPasswordRequest([System.ComponentModel.DataAnnotations.Required] string Password);

/// <summary>本人修改密码请求。</summary>
/// <param name="OldPassword">当前密码。</param>
/// <param name="NewPassword">新密码。</param>
public record PasswordRequest(string? OldPassword, string NewPassword);

/// <summary>登录后有权切换的租户选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Host">租户绑定域名。</param>
/// <param name="TenantType">租户隔离方式，1为共享库，2为独立库。</param>
/// <param name="Status">状态。</param>
public record TenantChoice(long Id, string Code, string Name, string Host, int TenantType, int Status);

/// <summary>域名匹配结果、租户品牌及登录选项。</summary>
/// <param name="Matched">是否匹配租户域名。</param>
/// <param name="TenantId">租户标识。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Logo">租户标志地址。</param>
/// <param name="Title">标题。</param>
/// <param name="ViceTitle">副标题。</param>
/// <param name="Watermark">水印文本。</param>
/// <param name="Copyright">版权信息。</param>
/// <param name="Icp">备案信息。</param>
/// <param name="CaptchaEnabled">登录是否要求验证码。</param>
public record Branding(bool Matched, long TenantId, string Code, string Name, string Logo, string Title, string ViceTitle,
    string Watermark, string Copyright, string Icp, bool CaptchaEnabled)
{
    /// <summary>本站登录背景图，没有配置时为空。</summary>
    public string? LoginBackground { get; init; }
    /// <summary>验证方式。</summary>
    public string? CaptchaMode { get; init; }
    /// <summary>外部验证公开站点键。</summary>
    public string? SiteKey { get; init; }
}

/// <summary>当前生效租户及品牌信息。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="TenantType">租户隔离方式，1为共享库，2为独立库。</param>
/// <param name="Logo">租户标志地址。</param>
/// <param name="Title">标题。</param>
/// <param name="ViceTitle">副标题。</param>
/// <param name="Watermark">水印文本。</param>
public record Space(long Id, string Code, string Name, int TenantType, string Logo, string Title, string ViceTitle, string Watermark)
{
    /// <summary>当前租户的登录背景图。</summary>
    public string? LoginBackground { get; init; }
}

/// <summary>工作台水印。间距、字号单位为像素，透明度为百分比。</summary>
public record WatermarkConfig(bool Enabled, int GapX, int GapY, int Opacity, int FontSize);

/// <summary>当前用户、租户与可用权限。</summary>
/// <param name="UserId">用户标识。</param>
/// <param name="Account">登录账号。</param>
/// <param name="RealName">真实姓名。</param>
/// <param name="NickName">昵称。</param>
/// <param name="Avatar">头像地址。</param>
/// <param name="Phone">联系电话。</param>
/// <param name="Email">电子邮箱。</param>
/// <param name="AccountType">账号类型，999为系统超管，888为租户管理员，777为普通用户。</param>
/// <param name="IsSuperAdmin">是否为系统超级管理员。</param>
/// <param name="MustChangePassword">是否要求修改初始密码。</param>
/// <param name="OrgId">组织标识。</param>
/// <param name="OrgName">组织名称。</param>
/// <param name="Tenant">当前生效的租户。</param>
/// <param name="OriginTenantId">原始登录租户标识。</param>
/// <param name="CanSwitchTenant">是否允许切换租户。</param>
/// <param name="Permissions">当前用户的有效权限码。</param>
/// <param name="SiteTitle">生效站点标题，展示时租户非空品牌标题优先。</param>
/// <param name="DefaultPageSize">当前租户普通列表的默认每页条数，已按上限截断。</param>
/// <param name="MaxPageSize">普通列表的每页条数上限，不适用于报表。</param>
public record MeInfo(long UserId, string Account, string RealName, string NickName, string Avatar, string Phone, string Email,
    int AccountType, bool IsSuperAdmin, bool MustChangePassword, long OrgId, string OrgName, Space Tenant,
    long OriginTenantId, bool CanSwitchTenant, string[] Permissions,
    string SiteTitle, int DefaultPageSize, int MaxPageSize)
{
    /// <summary>当前租户生效的工作台水印参数。</summary>
    public required WatermarkConfig WatermarkConfig { get; init; }
    /// <summary>性别。</summary>
    public int? Gender { get; init; }
    /// <summary>邮箱已确认。</summary>
    public bool EmailVerified { get; init; }
    /// <summary>当前租户的退出策略。</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public required string LogoutMode { get; init; }
    /// <summary>管理端会话下线策略 SELF、ALL 或 BOTH，仍需管理会话权限。</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public required string SessionAdmin { get; init; }
    /// <summary>当前有效且直接授予的权限，不含按钮隐含的页面权限。管理员按当前可用权限返回。</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public required string[] DirectPermissions { get; init; }
    /// <summary>当前数据域，宿主为 0。</summary>
    public long TenantId => Tenant.Id;
    /// <summary>代管或切换后所处的企业，未切换时为空。</summary>
    public Space? ActingTenant => Tenant.Id == OriginTenantId ? null : Tenant;
    /// <summary>是否有头像。</summary>
    public bool HasAvatar => !string.IsNullOrWhiteSpace(Avatar);
}

/// <summary>退出当前或全部终端。</summary>
public record LogoutRequest(string? Mode);

/// <summary>登录或切换身份后的令牌与用户信息。</summary>
/// <param name="AccessToken">访问令牌。</param>
/// <param name="RefreshToken">刷新令牌，轮换成功后使用新值。</param>
/// <param name="ExpiresIn">访问令牌有效秒数。</param>
/// <param name="RefreshExpiresIn">刷新令牌有效期，单位为秒。</param>
/// <param name="User">当前用户信息。</param>
public record LoginResult(string AccessToken, string RefreshToken, int ExpiresIn, int RefreshExpiresIn, MeInfo User);

/// <summary>令牌轮换请求。</summary>
/// <param name="RefreshToken">刷新令牌，轮换成功后使用新值。</param>
public record RefreshRequest(string? RefreshToken);

/// <summary>轮换后的访问令牌和刷新令牌。</summary>
/// <param name="AccessToken">访问令牌。</param>
/// <param name="RefreshToken">刷新令牌，轮换成功后使用新值。</param>
/// <param name="ExpiresIn">访问令牌有效秒数。</param>
/// <param name="RefreshExpiresIn">刷新令牌有效期，单位为秒。</param>
public record TokenPair(string AccessToken, string RefreshToken, int ExpiresIn, int RefreshExpiresIn);

/// <summary>企业账户找回请求。按账号或邮箱识别唯一归属，不公开命中结果。</summary>
/// <param name="Account">账号或邮箱。</param>
/// <param name="TenantId">可选企业标识，仅能收窄归属范围。</param>
public record ForgotRequest(string Account, long? TenantId = null);

/// <summary>确认链接并按需设置新密码。</summary>
public record LinkRequest(string Token, string? NewPassword = null);

/// <summary>绑定邮箱。</summary>
public record EmailRequest(string Email);
