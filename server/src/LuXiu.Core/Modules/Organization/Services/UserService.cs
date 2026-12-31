using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>员工档案与账号管理。</summary>
public sealed class UserService(Access access, RoleService roles, OrganizationService orgs, DictionaryService dictionaries, RefreshTickets tickets, ParameterService parameters, LanguageService languages)
{
    private Store Current => access.Current;

    // 主库按指定归属读取共享库账号，独立库仍受当前租户过滤。不把凭据读入路由目录。
    internal static List<User> RoutingAccounts(Store store, long owner, long? userId = null)
    {
        var rows = store.Rows<User>();
        if (store.Owner == Store.System) rows = rows.ClearFilter<ITenantIdFilter>();
        return rows.Where(u => u.TenantId == owner && u.Status == 1)
            .WhereIF(userId.HasValue, u => u.Id == userId)
            .WhereIF(owner == Store.System, u => u.AccountType == 999)
            .WhereIF(owner != Store.System, u => u.AccountType != 999)
            .Select(u => new User { Id = u.Id, TenantId = u.TenantId, Account = u.Account, Email = u.Email, Phone = u.Phone })
            .ToList();
    }

    internal static User? LoginAccount(Store store, long userId) =>
        store.Rows<User>().First(u => u.Id == userId && u.Status == 1);

    /// <summary>查询数据范围内的员工。</summary>
    public ISugarQueryable<User> Visible(string action = "user.view")
    {
        var rows = Current.Rows<User>();
        var ids = access.VisibleOrgs(action)?.ToList();
        if (ids == null) return rows;
        long self = access.IncludesSelf(action) ? access.User.Id : 0;
        return rows.Where(u => u.Id == self || ids.Contains(u.OrgId));
    }

    /// <summary>按权限处理展示字段。</summary>
    public void Present(List<User> rows, bool editing = false)
    {
        if (rows.Count == 0) return;
        var ids = rows.Select(x => x.Id).ToArray();
        var managerIds = rows.Where(u => u.ManagerUserId.HasValue).Select(u => u.ManagerUserId!.Value).Distinct().ToArray();
        var managers = managerIds.Length == 0 ? null : Current.Rows<User>().Where(u => managerIds.Contains(u.Id))
            .Select(u => new { u.Id, u.RealName }).ToList().ToDictionary(u => u.Id, u => u.RealName);
        var grants = Current.Rows<UserRole>().Where(x => ids.Contains(x.UserId)).ToList().ToLookup(x => x.UserId);
        var roleIds = grants.SelectMany(group => group).Select(g => g.RoleId).Distinct().ToArray();
        var names = Current.Rows<Role>().Where(r => roleIds.Contains(r.Id)).ToList().ToDictionary(r => r.Id, r => r.Name);
        var links = Current.Rows<UserOrganization>().Where(x => ids.Contains(x.UserId)).OrderBy(x => x.Id)
            .ToList().ToLookup(x => x.UserId, x => x.OrgId);
        var orgIds = rows.Select(x => x.OrgId).Concat(links.SelectMany(x => x)).Distinct().ToArray();
        var other = Current.Rows<UserPosition>().Where(x => ids.Contains(x.UserId)).ToList().ToLookup(x => x.UserId);
        foreach (var item in rows)
            item.PosIds = other[item.Id].Select(x => x.PosId).Prepend(item.PosId).Where(id => id > 0).Distinct().ToArray();
        var posIds = rows.SelectMany(x => x.PosIds).Distinct().ToArray();
        var departments = Current.Rows<Organization>().Where(x => orgIds.Contains(x.Id)).ToList().ToDictionary(x => x.Id);
        var positions = Current.Rows<Position>().Where(x => posIds.Contains(x.Id)).ToList().ToDictionary(x => x.Id);
        foreach (var row in rows)
        {
            row.ManagerName = row.ManagerUserId is long managerId ? managers?.GetValueOrDefault(managerId) : null;
            row.RoleIds = grants[row.Id].Select(x => x.RoleId).ToArray();
            row.RoleNames = row.RoleIds.Select(id => names.GetValueOrDefault(id) ?? "").ToArray();
            row.OrgName = departments.GetValueOrDefault(row.OrgId)?.Name ?? "";
            row.ExtraOrgIds = links[row.Id].Where(id => id != row.OrgId).ToArray();
            row.ExtraOrgNames = row.ExtraOrgIds.Select(id => departments.GetValueOrDefault(id)?.Name ?? "").ToArray();
            row.PosNames = row.PosIds.Select(id => positions.GetValueOrDefault(id)?.Name ?? "").ToArray();
            row.PosName = positions.GetValueOrDefault(row.PosId)?.Name ?? "";
            if (!editing || !access.Permissions.Contains("user.manage")) row.Phone = Mask(row.Phone);
        }
    }

    /// <summary>读取员工和角色信息。</summary>
    public User Get(long id, string action = "user.view")
    {
        var row = Visible(action).First(x => x.Id == id) ?? throw Fault.Missing();
        Present([row], true);
        return row;
    }

    internal User Mutable(long id, string action = "user.manage", bool adminChange = false)
    {
        // 角色维护者可能只有 role.manage，持久化时不能将展示用的掩码写回手机号。
        var row = Visible(action).First(x => x.Id == id) ?? throw Fault.Missing();
        if (access.Permissions.Contains("user.view")) access.CheckRow("user.view", row.OrgId, row.Id);
        row.RoleIds = Current.Rows<UserRole>().Where(r => r.UserId == id).Select(r => r.RoleId).ToArray();
        if (row.AccountType != 777 && !(adminChange && row.AccountType == 888 && row.Id != access.Tenant.AdminUserId) || row.Id == access.User.Id) throw new Fault(ErrorCodes.UserProtected);
        if (!access.Admin) foreach (var role in row.RoleIds) roles.CanAssign(role, action);
        return row;
    }

    internal User Prepare(long? id, UserInput input)
    {
        if (input.AccountType is not (null or 777)) throw new Fault(ErrorCodes.UserAccountTypeForbidden);
        var row = id.HasValue ? Mutable(id.Value, adminChange: input.IsAdmin.HasValue) : new User();
        row.Account = Key(input.Account);
        row.RealName = Required(input.RealName);
        row.JobNum = Optional(input.JobNum, 32);
        row.SortNo = Input.Present(input.SortNo);
        row.Remark = Optional(input.Remark, 500);
        row.JoinDate = input.JoinDate;
        if (input.ManagerUserId is long managerId && (managerId <= 0 || managerId == id ||
            !Current.Rows<User>().Any(u => u.Id == managerId && u.Status == 1)))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "managerUserId"));
        row.ManagerUserId = input.ManagerUserId;
        var language = Optional(input.LanguageCode, 32);
        if (language.Length > 0 && !languages.Available(access.Tenant).Any(l => l.Code == language))
            throw new Fault(ErrorCodes.LanguageInvalid);
        row.LanguageCode = language.Length == 0 ? null : language;
        row.NickName = Optional(input.NickName, 64);
        if (input.Phone == null || !input.Phone.Contains('*')) row.Phone = Optional(input.Phone, 32);
        if (row.Phone != "" && !Regex.IsMatch(row.Phone, @"^[0-9+() -]{5,32}$")) throw new Fault(ErrorCodes.UserPhoneInvalid);
        var address = ProfileRules.Email(input.Email);
        if (row.Email != address) row.EmailVerified = false;
        row.Email = address;
        if (input.Avatar != null) row.Avatar = Optional(input.Avatar, 512);
        row.Gender = input.Gender is null or >= 0 and <= 2 ? input.Gender : throw new Fault(ErrorCodes.UserGenderInvalid);
        row.OrgId = input.OrgId ?? 0;
        SetPositions(row, input.PosId, input.PosIds);
        if (input.IsAdmin.HasValue) SetAdmin(row, input.IsAdmin.Value);
        access.CheckRow("user.manage", row.OrgId, row.Id);
        if (row.OrgId != 0 && orgs.Get(row.OrgId, "user.manage").Status != 1) throw new Fault(ErrorCodes.UserOrgDisabled);
        var dict = dictionaries.All(false);
        if (!dict["employee_status"].Any(x => x.Value == input.EmployeeStatus)) throw new Fault(ErrorCodes.UserEmployeeStatusInvalid);
        if (!dict["employment_type"].Any(x => x.Value == input.EmploymentType)) throw new Fault(ErrorCodes.UserEmploymentTypeInvalid);
        row.EmployeeStatus = Required(input.EmployeeStatus);
        row.EmploymentType = Required(input.EmploymentType);
        row.Status = Status(input.Status);
        return row;
    }

    internal User ChangeStatus(long id, int status, int? version)
    {
        var row = Mutable(id);
        row.Status = Status(status);
        if (row.Status == 2) row.SecurityStamp = Guid.NewGuid().ToString("N");
        Current.Save(row, version);
        if (row.Status == 2) tickets.Invalidate(id);
        return row;
    }

    /// <summary>保存员工资料。</summary>
    public User Save(long? id, UserInput input)
    {
        var row = Prepare(id, input);
        var clearRoles = id.HasValue && input.IsAdmin == false && Current.Get<User>(id.Value).AccountType == 888
            && parameters.Policy("auth.admin_demotion_mode") == "MANUAL";
        if (id == null) row.InitialPassword = parameters.SetPassword(Current, row, input.InitialPassword, string.IsNullOrWhiteSpace(input.InitialPassword));
        else if (row.Status == 2) row.SecurityStamp = Guid.NewGuid().ToString("N");
        if (input.ExtraOrgIds != null)
        {
            row.ExtraOrgIds = input.ExtraOrgIds.Where(x => x != row.OrgId).Distinct().ToArray();
            foreach (var orgId in row.ExtraOrgIds)
                if (orgs.Get(orgId, "user.manage").Status != 1) throw new Fault(ErrorCodes.UserOrgDisabled);
        }
        var result = Persist(row, clearRoles ? [] : input.RoleIds, input.Version,
            positions: true, organizations: input.ExtraOrgIds != null);
        Present([result], true);
        if (row.Status == 2 || input.IsAdmin.HasValue && id.HasValue) tickets.Invalidate(row.Id);
        return result;
    }

    /// <summary>更新角色分配。</summary>
    public User Assign(long id, RoleAssignment input, string action = "user.manage")
    {
        var row = Mutable(id, action, input.IsAdmin.HasValue);
        var clearRoles = input.IsAdmin == false && row.AccountType == 888 && parameters.Policy("auth.admin_demotion_mode") == "MANUAL";
        if (input.IsAdmin.HasValue) SetAdmin(row, input.IsAdmin.Value);
        var result = Persist(row, clearRoles ? [] : input.RoleIds, input.Version, action: action);
        if (input.IsAdmin.HasValue) tickets.Invalidate(id);
        if (!access.Permissions.Contains("user.manage")) Present([result]);
        return result;
    }

    private User Persist(User row, long[]? roleIds, int? version, bool positions = false, string action = "user.manage", bool organizations = false)
    {
        var targets = (roleIds ?? row.RoleIds).Distinct().ToArray();
        foreach (var id in targets) roles.CanAssign(id, action);
        return Current.Atomic(() =>
        {
            if (row.Id == 0) Current.Add(row);
            else Current.Save(row, version);
            if (positions) WritePositions(row);
            if (organizations)
            {
                ClearOrganizations(row.Id);
                foreach (var orgId in row.ExtraOrgIds) Current.Add(new UserOrganization { UserId = row.Id, OrgId = orgId });
            }
            else if (row.Id != 0 && action == "user.manage") RemovePrimaryLink(row);
            if (roleIds != null)
            {
                Clear(row.Id);
                foreach (var role in targets) Current.Add(new UserRole { RoleId = role, UserId = row.Id });
                row.RoleIds = targets;
            }
            return row;
        });
    }

    private void Clear(long userId)
    {
        long tenantId = Current.TenantId;
        Current.Db.Deleteable<UserRole>().Where(x => x.TenantId == tenantId && x.UserId == userId).ExecuteCommand();
    }

    /// <summary>重置密码并更新安全标记。</summary>
    public Temporary Reset(long id, ResetInput? input)
    {
        var dedicated = !access.IsSystem && id == access.Tenant.AdminUserId;
        if (dedicated && (id == access.User.Id || !access.Admin || parameters.Policy("auth.dedicated_reset_mode") != "PERSONAL_ALLOWED"))
            throw Fault.Denied();
        var row = dedicated ? Visible("user.manage").First(x => x.Id == id && x.AccountType == 888 && x.Status == 1)
            ?? throw Fault.Missing() : Mutable(id, access.UserAction("user.reset_password"));
        var password = parameters.SetPassword(Current, row, input?.NewPassword, true);
        Current.Save(row, row.Version);
        tickets.Invalidate(id);
        return new(password);
    }

    /// <summary>删除员工账号。</summary>
    public void Delete(long id)
    {
        var row = Mutable(id);
        Current.Atomic(() =>
        {
            Clear(id);
            ClearPositions(id);
            ClearOrganizations(id);
            row.Account = "deleted-" + id;
            Current.Remove(row);
            return true;
        });
        tickets.Invalidate(id);
    }

    private void SetAdmin(User row, bool enabled)
    {
        if (!enabled && row.AccountType == 777) return;
        if (!access.Admin || access.IsSystem || row.Id != 0 && row.Id == access.Tenant.AdminUserId) throw Fault.Denied();
        if (enabled && parameters.Policy("auth.admin_grant_mode") != "PERSONAL_ALLOWED") throw Fault.Denied();
        row.AccountType = enabled ? 888 : 777;
        row.SecurityStamp = Guid.NewGuid().ToString("N");
    }

    private void SetPositions(User row, long? primary, long[]? requested)
    {
        if (primary is null or 0) throw new Fault(ErrorCodes.FieldRequired, ("field", "posId"));
        var ids = requested ?? (row.Id == 0 ? [] : Current.Rows<UserPosition>().Where(x => x.UserId == row.Id)
            .Select(x => x.PosId).ToArray());
        var selected = ids.Prepend(primary.Value).Distinct().ToArray();
        if (selected.Any(id => id <= 0) ||
            Current.Rows<Position>().Count(x => selected.Contains(x.Id) && x.Status == 1) != selected.Length)
            throw new Fault(ErrorCodes.UserPositionDisabled);
        row.PosId = primary.Value;
        row.PosIds = selected;
    }

    internal void WritePositions(User row)
    {
        ClearPositions(row.Id);
        foreach (var posId in row.PosIds.Where(id => id != row.PosId)) Current.Add(new UserPosition { UserId = row.Id, PosId = posId });
    }

    private void ClearOrganizations(long id) =>
        Current.Db.Deleteable<UserOrganization>().Where(x => x.UserId == id && x.TenantId == Current.TenantId).ExecuteCommand();

    internal void RemovePrimaryLink(User row)
    {
        if (row.OrgId > 0) Current.Db.Deleteable<UserOrganization>()
            .Where(x => x.TenantId == Current.TenantId && x.UserId == row.Id && x.OrgId == row.OrgId).ExecuteCommand();
    }

    private void ClearPositions(long id) =>
        Current.Db.Deleteable<UserPosition>().Where(x => x.UserId == id && x.TenantId == Current.TenantId).ExecuteCommand();

    /// <summary>同一事务调岗并同步历史资源归属。</summary>
    public int Move(TransferInput input) => Current.Atomic(() =>
    {
        if (input.UserIds is not { Length: > 0 and <= 100 }) throw new Fault(ErrorCodes.MembersInvalid);
        var target = parameters.Policy("org.transfer_target_scope") == "OPERATION_SCOPE"
            ? orgs.Get(input.TargetOrgId, "user.manage") : Current.Get<Organization>(input.TargetOrgId);
        if (target.Status != 1) throw new Fault(ErrorCodes.UserOrgDisabled);
        int changed = 0;
        foreach (var uid in input.UserIds.Distinct().Order())
        {
            var row = Mutable(uid);
            if (row.OrgId == target.Id) continue;
            orgs.Reassign(row.OrgId, target.Id, uid);
            row.OrgId = target.Id;
            RemovePrimaryLink(row);
            Current.Save(row, row.Version);
            changed++;
        }
        return changed;
    });

    /// <summary>在目标企业内轮换开户管理员密码，同时解除锁定并注销旧票据。</summary>
    public AdminReset ResetAdministrator(Store store, long administratorId)
    {
        var user = store.Get<User>(administratorId);
        if (user.AccountType != 888) throw Fault.Denied();
        var password = parameters.SetPassword(store, user, null, true)!;
        store.Atomic(() =>
        {
            AccountLockService.Reset(store, user.Id);
            return store.Save(user, user.Version);
        });
        tickets.Invalidate(user.Id);
        return new AdminReset(user.Id, user.Account, password);
    }

    internal User AssignRoles(long id, RoleAssignment input) => Assign(id, input, access.UserAction("user.assign"));

    internal User SetStatus(long id, StatusChange input)
    {
        var row = ChangeStatus(id, input.Status, input.Version);
        Present([row], true);
        return row;
    }

    internal bool Unlock(long id)
    {
        var user = Get(id, access.UserAction("user.unlock"));
        if (user.AccountType != 777 && !access.Admin) throw Fault.Denied();
        AccountLockService.Reset(Current, user.Id);
        return true;
    }

    internal Page<LockHistory> LockHistory(Query query, bool? locked, long? userId)
    {
        var ids = Visible(access.UserAction("user.unlock")).Select(x => x.Id).ToList();
        var now = DateTime.UtcNow;
        var key = query.Text;
        query.SortOrder ??= "desc";
        return query.Read(Current.Rows<LockHistory>().Where(h => ids.Contains(h.UserId))
            .WhereIF(key != "", h => h.Account.Contains(key)).WhereIF(userId.HasValue, h => h.UserId == userId)
            .WhereIF(locked == true, h => h.UnlockedAt == null && h.LockedUntil > now)
            .WhereIF(locked == false, h => h.UnlockedAt != null || h.LockedUntil <= now));
    }

    /// <summary>获取当前域启用的安全告警接收人。</summary>
    public static List<long> AdministratorIds(Store store) =>
        store.Rows<User>().Where(u => u.Status == 1 && (u.AccountType == 888 || u.AccountType == 999))
            .Select(u => u.Id).ToList();

    /// <summary>到期提醒发送到宿主运营账号，或指定企业管理员。</summary>
    public static List<long> ExpiryRecipients(Store store) =>
        store.Rows<User>().Where(u => u.Status == 1).WhereIF(store.Owner != Store.System, u => u.AccountType == 888)
            .Select(u => u.Id).ToList();

    /// <summary>发起代管操作的宿主账号仍须有效并完成首次密码更改。</summary>
    public static bool ActiveSuperAdmin(Store main, long id) => main.Rows<User>()
        .Any(u => u.Id == id && u.Status == 1 && u.AccountType == 999 && !u.MustChangePassword);

    /// <summary>只加载原始登录域内仍有效的账号。</summary>
    public static User SessionAccount(Store origin, long id) =>
        origin.Rows<User>().First(u => u.Id == id && u.Status == 1) ?? throw Fault.Login();

    // 保留已用时间步，防止跨凭证、跨节点和重启后的并发重放。资料编辑不回写该列。
    internal static bool ConsumeTotp(Store store, User user, long step) =>
        store.Db.Ado.ExecuteCommand(
            "UPDATE sys_user SET totp_last_step=@step WHERE tenant_id=@owner AND id=@id AND version=@version " +
            "AND status=1 AND is_deleted=0 AND totp_enabled=1 AND (totp_last_step IS NULL OR totp_last_step<@step)",
            new { step, owner = store.Owner, id = user.Id, version = user.Version }) == 1;

    internal static void ChangeTotp(Store store, User user, string? encryptedSecret, long? initialStep) =>
        store.Atomic(() =>
        {
            user.TotpEnabled = encryptedSecret != null;
            user.EncryptedTotpSecret = encryptedSecret;
            store.Save(user, user.Version);
            store.Db.Ado.ExecuteCommand("UPDATE sys_user SET totp_last_step=@step WHERE tenant_id=@owner AND id=@id",
                new { step = initialStep, owner = store.Owner, id = user.Id });
            return true;
        });

    /// <summary>仅写入本次认证的登录时间。</summary>
    public static void RecordLogin(Store store, long userId)
    {
        var owner = store.Owner;
        store.Db.Updateable<User>().SetColumns(x => x.LastLoginAt == DateTime.UtcNow)
            .Where(x => x.TenantId == owner && x.Id == userId).ExecuteCommand();
    }

    /// <summary>在原始账号所在的数据域中保存新密码。</summary>
    public static void ChangePassword(Store store, ParameterService settings, User user, PasswordRequest input)
    {
        if (store.Owner != user.TenantId) throw Fault.Denied();
        if (!user.MustChangePassword && !Valid(user, input.OldPassword)) throw new Fault(ErrorCodes.CurrentPasswordInvalid);
        if (string.IsNullOrWhiteSpace(input.NewPassword)) throw new Fault(ErrorCodes.NewPasswordRequired);
        if (Valid(user, input.NewPassword)) throw new Fault(ErrorCodes.PasswordUnchanged);
        settings.SetPassword(store, user, input.NewPassword, false);
        store.Save(user, user.Version);
    }
}
