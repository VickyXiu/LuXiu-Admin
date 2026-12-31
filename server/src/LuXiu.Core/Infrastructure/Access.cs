namespace LuXiu.Core;

/// <summary>当前请求的租户身份、菜单授权与数据范围。</summary>
public sealed class Access(Database db, IConfiguration cfg)
{
    /// <summary>当前生效的租户。</summary>
    public IWorkspace Tenant { get; private set; } = null!;
    /// <summary>当前用户信息。</summary>
    public User User { get; private set; } = null!;
    /// <summary>原始登录用户。</summary>
    public User Origin { get; private set; } = null!;
    /// <summary>原始登录租户标识。</summary>
    public long OriginId => Origin.TenantId;
    /// <summary>当前请求是否处于系统宿主域。</summary>
    public bool IsSystem => Tenant.Id == Store.System;
    /// <summary>原始账号是否为系统超级管理员。</summary>
    public bool Super => Origin.AccountType == 999 && OriginId == Store.System;
    /// <summary>当前用户是否拥有管理身份。</summary>
    public bool Admin => Super || User.AccountType == 888;
    /// <summary>当前租户存储。</summary>
    public Store Current => db.For(Tenant);
    /// <summary>当前用户的有效权限码。</summary>
    public HashSet<string> Permissions { get; } = [];
    /// <summary>当前作用域可用的菜单。</summary>
    public List<Menu> Available { get; private set; } = [];
    private List<Menu>? grantable;
    /// <summary>代管企业时，超管本人可排查所有功能，但只能把该企业已获授权的菜单授予员工。</summary>
    public List<Menu> Grantable => Super && !IsSystem ? grantable ??= TenantMenus(db, Tenant) : Available;
    /// <summary>角色列表。</summary>
    public List<Role> Roles { get; private set; } = [];
    /// <summary>已授权菜单标识集合。</summary>
    public HashSet<long> Granted { get; } = [];
    /// <summary>是否具备租户切换能力。</summary>
    public bool CanSwitch => Super || cfg.GetSection($"Memberships:{Origin.Id}").GetChildren().Any();
    /// <summary>判断原账号能否进入指定租户。</summary>
    public bool CanEnter(long id) => Super || id == OriginId || MemberId(id) > 0;
    private long MemberId(long id) => cfg.GetValue<long>($"Memberships:{Origin.Id}:{id}");

    /// <summary>绑定已验签应用的租户和审计主体，不授予员工或管理员角色。</summary>
    public void LoadApplication(IWorkspace target, OpenApiApp app, OpenEndpoint endpoint)
    {
        if (app.TenantId != target.Id) throw Fault.Denied();
        CheckTenant(target);
        Tenant = target;
        db.SelectTenant(target);
        User = Origin = new User { TenantId = target.Id, Id = app.Id, RealName = app.Name, Account = app.AppKey };
        Available = TenantMenus(db, Tenant);
        var scope = app.Grants.FirstOrDefault(g => g.Code == endpoint.Code);
        if (scope?.TenantIds is { } tenants)
        {
            if (!IsSystem || tenants.Length == 0 || !endpoint.SupportsTenants) throw Fault.Denied();
            ApplicationTenants = tenants;
        }
        else if (scope != null)
        {
            if (IsSystem || scope.OrgIds is not { Length: > 0 } ids || !endpoint.SupportsDepartments) throw Fault.Denied();
            applicationRange = Current.Rows<Organization>().Where(o => ids.Contains(o.Id) && o.Status == 1)
                .Select(o => o.Id).ToList().ToHashSet();
            if (applicationRange.Count == 0) throw Fault.Denied();
            User.OrgId = ids.First(applicationRange.Contains);
        }
        var menus = Available.Where(m => m.PermissionCode != "" && (IsSystem || m.BuiltIn)).ToLookup(m => m.PermissionCode);
        if (endpoint.Permission.Length > 0 && !menus.Contains(endpoint.Permission)) throw new Fault(ErrorCodes.OpenScope);
        var allowed = app.AllowedScopes.ToHashSet();
        var enabled = Current.Effective<EndpointPolicy>().Where(x => x.Enabled && !x.Maintenance).Select(x => x.Code).ToList().ToHashSet();
        foreach (var e in OpenCatalogSeed.All.Where(e => allowed.Contains(e.Code) && enabled.Contains(e.Code)
                     && (e.Realm == "SYSTEM") == IsSystem && menus.Contains(e.Permission)))
        {
            // 报表、打印、角色分配等组合操作不能扩大底层数据权限。
            var range = app.Grants.FirstOrDefault(g => g.Code == e.Code);
            if (range != null && e != endpoint &&
                (range.OrgIds == null || applicationRange == null || !applicationRange.IsSubsetOf(range.OrgIds))) continue;
            Permissions.Add(e.Permission);
            Granted.UnionWith(menus[e.Permission].Select(m => m.Id));
        }
        if (endpoint.Code == "tenant.notice.upload")
        {
            if (!menus.Contains("file.upload")) throw Fault.Denied();
            Permissions.Add("file.upload");
            Permissions.Add("notice.view");
        }
        db.SetActor(app);
    }

    /// <summary>加载目标租户身份和有效权限。</summary>
    public void Load(User origin, IWorkspace target)
    {
        Origin = origin;
        if (origin.Status != 1 || (OriginId == Store.System) != Super || !CanEnter(target.Id)) throw new Fault(ErrorCodes.TenantSwitchForbidden);
        CheckTenant(target);
        Tenant = target;
        db.SelectTenant(target);
        User = Super || target.Id == OriginId ? origin : Current.Get<User>(MemberId(target.Id));
        if (User.Status != 1 || (User.AccountType == 999 && !Super)) throw Fault.Denied();
        db.SetActor(origin);
        Permissions.Clear();
        Granted.Clear();
        grantable = null;
        Roles = [];
        Available = Super ? EnabledMenus(db.Main, true) : TenantMenus(db, Tenant);
        if (User.MustChangePassword || Origin.MustChangePassword) return;
        assignments = [];
        if (!Admin)
        {
            var uid = User.Id;
            var assigned = Current.Rows<UserRole>().Where(x => x.UserId == uid).Select(x => x.RoleId).ToList();
            Roles = Current.Rows<Role>().Where(r => r.Status == 1 && assigned.Contains(r.Id)).ToList();
            var ids = Roles.Select(r => r.Id).ToList();
            assignments = Current.Rows<RoleMenu>().Where(x => ids.Contains(x.RoleId)).ToList();
            Granted.UnionWith(assignments.Select(x => x.MenuId));
            foreach (var grant in Available.Where(m => Granted.Contains(m.Id)).ToList())
            {
                var parent = Available.FirstOrDefault(m => m.Id == grant.ParentId);
                if (parent != null && Implies(grant.PermissionCode, parent.PermissionCode)) Granted.Add(parent.Id);
            }
        }
        if (Super)
        {
            // 导航停用不能撤销超管权限，否则停用菜单管理后将无法恢复。
            Permissions.UnionWith(db.Main.Rows<Menu>().Where(m => m.PermissionCode != "").Select(m => m.PermissionCode).ToList());
            return;
        }
        foreach (var m in Available.Where(m => Admin || Granted.Contains(m.Id)))
            if (m.PermissionCode.Length > 0) Permissions.Add(m.PermissionCode);
    }

    /// <summary>实时读取主库授权，授权撤销后无需等待会话或缓存过期。</summary>
    public static List<Menu> TenantMenus(Database database, IWorkspace tenant)
    {
        var menus = EnabledMenus(database.Main, tenant.Id == Store.System);
        if (tenant.Id == Store.System) return menus;
        var grant = database.Main.Rows<TenantFeatureGrant>().First(g => g.TenantId == tenant.Id);
        return FeaturePolicy.Limit(menus, grant);
    }

    /// <summary>筛选当前租户类型下启用的菜单。</summary>
    public static List<Menu> EnabledMenus(Store main, bool system)
    {
        // A disabled or out-of-scope parent also removes the subtree from authorization.
        var children = main.Rows<Menu>().Where(m => m.Status == 1).OrderBy(m => m.SortNo).ToList()
            .Where(m => OrganizationRules.InScope(m, system)).ToLookup(m => m.ParentId);
        List<Menu> result = [];
        var parents = new Queue<long>();
        parents.Enqueue(0);
        while (parents.TryDequeue(out var parent))
            foreach (var node in children[parent])
            {
                result.Add(node);
                parents.Enqueue(node.Id);
            }
        return result;
    }

    /// <summary>判断菜单是否属于当前租户作用域。</summary>
    public bool InScope(Menu menu) => OrganizationRules.InScope(menu, Super);
    /// <summary>校验当前身份持有指定权限。</summary>
    public void Require(string code)
    {
        if (!Permissions.Contains(code) || (!Super && !IsSystem && code.StartsWith("system."))) throw Fault.Denied();
    }

    /// <summary>当前签名路由可处理的目标企业编号。</summary>
    public long[]? ApplicationTenants { get; private set; }
    internal bool CanViewBranding => Permissions.Contains("settings.view") || Permissions.Contains("settings.manage");

    private HashSet<long>? applicationRange;
    private List<RoleMenu> assignments = [];

    // 管理动作隐含同模块读取；有显式读取范围时使用该范围。
    private static bool Implies(string code, string view) =>
        view == "oa.definition.view" && code == "oa.definition.publish" ||
        view == "oa.instance.view" && code is "oa.instance.withdraw" or "oa.instance.remind" or "oa.instance.print" or "oa.monitor" ||
        view == "oa.task.view" && code is "oa.task.approve" or "oa.task.transfer" or "oa.task.delegate" or "oa.task.sign" or "oa.task.cc" or "oa.cc.view" or "oa.delegate.manage" ||
        view == "file.view" && code is "file.transfer" or "file.delete" or "file.restore" or "file.purge" or "file.download" or "file.upload" ||
        view == "user.view" && code is "user.assign" or "user.reset_password" or "user.unlock" ||
        code.EndsWith(".manage", StringComparison.Ordinal) && view == code[..^6] + "view";

    private IEnumerable<(Role Role, RoleMenu Grant)> ForAction(string action)
    {
        var lookup = Available.ToDictionary(x => x.Id, x => x.PermissionCode);
        foreach (var role in Roles)
        {
            var rows = assignments.Where(x => x.RoleId == role.Id && lookup.ContainsKey(x.MenuId)).ToList();
            var exact = rows.Where(x => lookup[x.MenuId] == action).ToList();
            foreach (var grant in exact.Count > 0 ? exact : rows.Where(x => Implies(lookup[x.MenuId], action)))
                yield return (role, grant);
        }
    }

    /// <summary>是否包含本人数据。</summary>
    public bool IncludesSelf(string action) => Admin ||
        ForAction(action).Any(x => (x.Grant.DataScope ?? x.Role.DataScope) == 4);

    /// <summary>只合并授予该动作的角色范围。空引用表示不限部门。</summary>
    public HashSet<long>? VisibleOrgs(string action = "user.view")
    {
        if (db.Main.Actor.ActorType == ActorTypes.OpenApi) return applicationRange;
        if (Admin) return null;
        HashSet<long> ids = [];
        foreach (var (role, grant) in ForAction(action))
        {
            var scope = grant.DataScope ?? role.DataScope;
            if (scope == 1) return null;
            if (scope == 5)
            {
                if (grant.DataScope.HasValue) ids.UnionWith(grant.OrgIds ?? []);
                else ids.UnionWith(Current.Rows<RoleOrg>().Where(o => o.RoleId == role.Id).Select(o => o.OrgId).ToList());
            }
            if (scope is not (2 or 3) || User.OrgId <= 0) continue;
            ids.Add(User.OrgId);
            if (scope != 2) continue;
            var children = Current.Rows<Organization>().ToList().ToLookup(o => o.ParentId);
            var pending = new Queue<long>([User.OrgId]);
            var seen = new HashSet<long>();
            while (pending.TryDequeue(out var id))
                if (seen.Add(id))
                    foreach (var child in children[id]) { ids.Add(child.Id); pending.Enqueue(child.Id); }
        }
        return ids;
    }

    /// <summary>校验行归属与当前动作的交集。</summary>
    public void CheckRow(string action, long? org, long? owner = null)
    {
        if (VisibleOrgs(action) is { } range && !range.Contains(org ?? 0)
            && !(owner == User.Id && IncludesSelf(action))) throw Fault.Denied();
    }
    internal string UserAction(string permission) => Permissions.Contains(permission) ? permission : "user.manage";
    internal bool DirectGrant(string action) => Admin || db.Main.Actor.ActorType == ActorTypes.OpenApi && Permissions.Contains(action) || Available.Any(m => m.PermissionCode == action &&
        assignments.Any(a => a.MenuId == m.Id));
}
