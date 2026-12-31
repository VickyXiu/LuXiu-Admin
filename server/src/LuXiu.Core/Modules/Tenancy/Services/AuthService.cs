using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

/// <summary>登录身份和会话管理。</summary>
public sealed class AuthService(Database db, Access access, ISessions sessions, SymmetricSecurityKey key, RefreshTickets tickets, AccountLockService locks,
    ParameterService parameters, RuntimeSettingService settings)
{
    private const int Lifetime = 7200;
    private Session? active;
    internal string CurrentSessionId => active?.Sid ?? throw Fault.Login();
    private IWorkspace originTenant = null!;
    private string Stamp() => Session.ComputeStamp(originTenant, access.Tenant, access.Origin, access.User);
    /// <summary>请求所属租户。</summary>
    public long RequestTenant { get; private set; }

    /// <summary>验证当前请求并加载租户身份。</summary>
    public void Authenticate(ClaimsPrincipal claims)
    {
        long Read(string c) => long.TryParse(claims.FindFirstValue(c), out var value) ? value : throw Fault.Login();
        var id = Read("sub");
        active = sessions.Find((Read("origin_tenant_id"), id), claims.FindFirstValue("sid") ?? "");
        if (active == null || active.Sid != claims.FindFirstValue("sid")) throw Fault.Login();
        Restore(id, Read("origin_tenant_id"), Read("tenant_id"), claims.FindFirstValue("stamp"));
    }

    private void Restore(long id, long originId, long tenantId, string? stamp)
    {
        RequestTenant = tenantId;
        originTenant = db.Workspace(originId);
        CheckTenant(originTenant);
        var user = UserService.SessionAccount(db.For(originTenant), id);
        access.Load(user, tenantId == originId ? originTenant : db.Workspace(tenantId));
        if (stamp != Stamp()) throw Fault.Login();
        active = tickets.Touch(id, active!);
    }

    /// <summary>轮换令牌并重新校验会话。</summary>
    public TokenPair Refresh(string? raw)
    {
        var (ticket, current) = tickets.Validate(raw);
        active = current;
        try
        {
            Restore(ticket.UserId, ticket.OriginId, ticket.TenantId, ticket.Stamp);
        }
        catch (Fault)
        {
            tickets.Revoke(ticket.OriginId, ticket.UserId, ticket.Sid);
            throw new Fault(ErrorCodes.RefreshTokenInvalid);
        }
        var result = Issue(true);
        return new(result.AccessToken, result.RefreshToken, result.ExpiresIn, result.RefreshExpiresIn);
    }

    /// <summary>使用原始登录身份复核锁屏密码，切换租户不改变密码所属账号。</summary>
    public void VerifyPassword(string password) => locks.VerifyPassword(db.For(originTenant), access.Origin, password);

    /// <summary>读取当前用户与租户信息。</summary>
    public MeInfo Me()
    {
        var t = access.Tenant;
        var u = access.User;
        long orgId = u.TenantId == t.Id ? u.OrgId : 0;
        string name = orgId == 0 ? "" : OrganizationService.Name(access.Current, orgId);
        var maximum = parameters.MaximumPageSize;
        return new(u.Id, u.Account, u.RealName, u.NickName, u.Avatar, Mask(u.Phone), u.Email, u.AccountType, access.Super,
            u.MustChangePassword || access.Origin.MustChangePassword, orgId, name,
            new(t.Id, t.Code, t.Name, t.TenantType, t.Logo, t.Title, t.ViceTitle, t.Watermark) { LoginBackground = t.LoginBackground },
            access.OriginId, access.CanSwitch, access.Permissions.Order().ToArray(),
            parameters.SiteTitle(t), parameters.DefaultPageSize(maximum), maximum)
        {
            WatermarkConfig = new(settings.Number("watermark.enabled") == 1, settings.Number("watermark.gap_x"),
                settings.Number("watermark.gap_y"), settings.Number("watermark.opacity"), settings.Number("watermark.font_size")),
            Gender = u.Gender, EmailVerified = u.EmailVerified,
            LogoutMode = parameters.Policy("auth.logout_mode"),
            SessionAdmin = parameters.Policy("auth.session_admin"),
            DirectPermissions = access.Permissions.Where(access.DirectGrant).Order().ToArray()
        };
    }

    /// <summary>验证账号并创建会话。</summary>
    public LoginResult Login(LoginRequest input, IWorkspace tenant)
    {
        originTenant = tenant;
        RequestTenant = tenant.Id;
        CheckTenant(tenant);
        var store = db.For(tenant);
        var account = input.Account.Trim();
        var user = locks.Check(store, account, input.Password);
        return CompleteLogin(tenant, user);
    }

    internal void SetRequestTenant(long id) => RequestTenant = id;

    internal LoginResult CompleteLogin(IWorkspace tenant, User user)
    {
        originTenant = tenant;
        RequestTenant = tenant.Id;
        CheckTenant(tenant);
        var store = db.For(tenant);
        if (user.TenantId != tenant.Id || user.Status != 1 || (tenant.Id == Store.System) != (user.AccountType == 999)) throw new Fault(ErrorCodes.LoginFailed);
        access.Load(user, tenant);
        UserService.RecordLogin(store, user.Id);
        return Issue();
    }

    /// <summary>结束当前会话。</summary>
    public void Logout(string? mode = null)
    {
        var policy = parameters.Policy("auth.logout_mode");
        var restricted = access.Origin.MustChangePassword || access.User.MustChangePassword;
        mode ??= policy == "ALL" && !restricted ? "ALL" : "CURRENT";
        if (mode is not ("CURRENT" or "ALL")) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "mode"));
        if (!restricted && policy != "BOTH" && mode != policy) throw new Fault(ErrorCodes.SessionPolicyDenied);
        if (mode == "ALL") tickets.Invalidate(access.Origin.Id);
        else tickets.Revoke(access.OriginId, access.Origin.Id, active!.Sid);
    }

    /// <summary>为当前身份签发令牌。</summary>
    public LoginResult Issue(bool rotating = false)
    {
        var u = Me();
        var next = rotating ? active!.Sid : Guid.NewGuid().ToString("N");
        var stamp = Stamp();
        var payload = new JwtPayload("LuXiu", "LuXiu.Web", null, DateTime.UtcNow, DateTime.UtcNow.AddSeconds(Lifetime))
        {
            ["sub"] = access.Origin.Id.ToString(), ["account"] = u.Account, ["tenant_id"] = u.Tenant.Id.ToString(),
            ["origin_tenant_id"] = u.OriginTenantId.ToString(), ["org_id"] = u.OrgId.ToString(),
            ["account_type"] = u.AccountType, ["sid"] = next, ["stamp"] = stamp, ["jti"] = Guid.NewGuid().ToString("N")
        };
        var token = new JwtSecurityToken(new JwtHeader(new SigningCredentials(key, SecurityAlgorithms.HmacSha256)), payload);
        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        var refresh = tickets.Issue(access, stamp, next, active, rotating, Lifetime);
        return new(jwt, refresh, Lifetime, RefreshTickets.Lifetime, u);
    }

    internal LoginResult SwitchTenant(SwitchRequest input)
    {
        if (!access.CanSwitch || !access.CanEnter(input.TenantId)) throw new Fault(ErrorCodes.TenantSwitchForbidden);
        access.Load(access.Origin, db.Workspace(input.TenantId));
        return Issue();
    }

    internal LoginResult ChangePassword(PasswordRequest input)
    {
        var user = access.User;
        UserService.ChangePassword(db.For(user.TenantId), parameters, user, input);
        access.Load(access.Origin, access.Tenant);
        return Issue();
    }
}
