using System.Text.RegularExpressions;

namespace LuXiu.Core;

/// <summary>租户开户与生命周期管理。</summary>
public sealed class TenantService(Database db, RefreshTickets tickets, IConfiguration cfg, IDistributedLock locks,
    TenantFeatureService features, UserService users, ParameterService parameters, CapDatabases messages)
{
    private Store Main => db.Main;

    /// <summary>只为调用方已授权的记录批量查询企业名称。</summary>
    internal static Dictionary<long, string> Names(Store main, IEnumerable<long> tenantIds)
    {
        var owners = tenantIds.ToHashSet();
        var includeHost = owners.Remove(Store.System);
        var ids = owners.ToArray();
        Dictionary<long, string> names = ids.Length == 0 ? [] : main.Rows<Tenant>().Where(t => ids.Contains(t.Id))
            .Select(t => new { t.Id, t.Name }).ToList().ToDictionary(t => t.Id, t => t.Name);
        if (includeHost) names.Add(Store.System, main.Rows<SystemBranding>().Single().Title);
        return names;
    }

    private void Configure(Tenant t, TenantInput input)
    {
        TenantRules.Check(t, input);
        var host = Optional(input.Host, 255).TrimEnd('.').ToLowerInvariant();
        var code = Key(input.Code);
        if (host != "" && Uri.CheckHostName(host) == UriHostNameType.Unknown) throw new Fault(ErrorCodes.TenantHostInvalid);
        var id = t.Id;
        if (Main.Rows<Tenant>().Any(x => x.Id != id && (x.Code == code || (host != "" && x.Host == host)))) throw new Fault(ErrorCodes.TenantDuplicate);
        if (input.TenantType == 2)
        {
            var dbType = Present(input.DbType);
            var key = Optional(input.ConfigId, 64).ToLowerInvariant();
            if (key == Store.MainConfigId || !Regex.IsMatch(key, "^[a-z0-9_-]+$")) throw new Fault(ErrorCodes.TenantConfigIdInvalid);
            if (Main.Rows<Tenant>().Any(x => x.Id != id && x.ConfigId == key)) throw new Fault(ErrorCodes.TenantConfigIdDuplicate);
            if (id != 0 && (key != t.ConfigId || input.DbType != t.DbType)) throw new Fault(ErrorCodes.TenantConfigIdImmutable);
            t.DbType = dbType;
            t.ConfigId = key;
            string conn = Optional(input.Connection, 2000);
            if (conn != "" && conn != "******") t.Connection = db.Protect(conn);
            else if (t.DbType == 2 && t.Connection.Length == 0) t.Connection = db.Protect(key);
            var raw = Optional(input.SlaveConnections, 4800);
            if (raw is not ("" or "******" or "[]"))
            {
                if (TenantRules.HasReplicas(raw)) t.SlaveConnections = db.Protect(raw);
            }
            db.Route(t);
        }
        t.Code = code;
        t.Name = Required(input.Name, 100);
        t.Host = host;
        t.TenantType = Present(input.TenantType);
        t.Status = Status(input.Status);
        SetExpiry(t, input.ExpireTime);
        ApplyBranding(t, new(input.Title, input.ViceTitle, input.Logo, input.Watermark, input.Icp, input.Copyright, t.Version));
        t.Remark = Optional(input.Remark, 500);
    }

    internal static void ApplyBranding(IWorkspace t, SiteBranding input)
    {
        t.Title = Optional(input.Title, 120);
        t.ViceTitle = Optional(input.ViceTitle, 180);
        t.Logo = Optional(input.Logo, 500);
        t.Watermark = Optional(input.Watermark, 120);
        t.Icp = Optional(input.Icp, 120);
        t.Copyright = Optional(input.Copyright, 200);
        if (t.Logo.Length == 0) return;
        if (t.Logo.Any(char.IsControl) || t.Logo.Contains('\\') || t.Logo.StartsWith("//") ||
            !(t.Logo.StartsWith('/') || Uri.TryCreate(t.Logo, UriKind.Absolute, out var uri) &&
                uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0 && uri.Host.Length > 0))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "logo"));
    }

    /// <summary>更新租户到期时间。</summary>
    public static void SetExpiry(Tenant tenant, DateTime? expiry)
    {
        if (tenant.Id != 0 && tenant.ExpireTime != expiry) tenant.ExpiryUpdatedAt = DateTime.UtcNow;
        if (tenant.ExpireTime != expiry) tenant.ExpiredAt = null;
        tenant.ExpireTime = expiry;
    }

    internal static Organization CreateRoot(Store main, IConfiguration cfg, IWorkspace t)
    {
        return new Organization
        {
            Id = t.Id == Store.System ? SeedId.For<Organization>("system") : Yitter.IdGenerator.YitIdHelper.NextId(),
            TenantId = t.Id, ParentId = 0,
            Code = t.Id == Store.System ? "system" : t.Code, Name = t.Name, OrgType = ParameterService.Resolve(main, cfg, null, "org.root_type"),
            SortNo = int.Parse(ParameterService.Resolve(main, cfg, null, "org.root_sort_no")),
            Status = (int)CommonStatusEnum.Enabled
        };
    }

    /// <summary>创建租户、根组织与初始管理员。</summary>
    public Tenant Create(TenantInput input, int minimum, Action<Tenant> grant)
    {
        if (!input.PackageId.HasValue && input.GrantedMenuIds is not { Length: > 0 })
            throw new Fault(ErrorCodes.FeatureInvalid);
        var t = new Tenant();
        Configure(t, input);
        var admin = new User { Id = Yitter.IdGenerator.YitIdHelper.NextId(), AccountType = 888, SortNo = 0, Status = (int)CommonStatusEnum.Enabled,
            Account = Key(input.AdminAccount), RealName = Required(input.AdminRealName, 64) };
        t.InitialPassword = Password(admin, input.AdminPassword, string.IsNullOrWhiteSpace(input.AdminPassword), minimum,
            int.Parse(ParameterService.Resolve(db.Main, cfg, null, "auth.minimum_score")),
            int.Parse(ParameterService.Resolve(db.Main, cfg, null, "auth.temporary_minutes")));
        t.AdminUserId = admin.Id;
        t.Id = Yitter.IdGenerator.YitIdHelper.NextId();
        var root = CreateRoot(Main, cfg, t);
        admin.OrgId = root.Id;
        var checks = new StartupChecks(cfg, messages);
        using var lease = t.TenantType == 2 ? checks.AcquireLock(locks) : null;
        return Main.Atomic(() =>
        {
            Main.Add(t);
            grant(t);
            if (lease != null) checks.Prepare(db.For(t), lease.Lost, provision: true);
            var writer = t.TenantType == 2 ? db.For(t) : Main;
            writer.Atomic(() =>
            {
                // 共享库沿用主库事务，独立库仅在本地写入开户必需的三行。
                void Insert<T>(T row) where T : EntityBaseTenant, new()
                {
                    row.TenantId = t.Id;
                    if (row.Id == 0) row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
                    row.UpdatedAt = row.CreatedAt = DateTime.UtcNow;
                    writer.Actor.StampCreation(row);
                    writer.Db.Insertable(row).ExecuteCommand();
                }
                Insert(root);
                Insert(admin);
                Insert(StorageSeed.Local(true));
                return true;
            });
            AccountDirectoryService.AddAdministrator(Main, t, admin);
            return t;
        });
    }

    // 授权变更和租户删除共用同一行锁，避免删除时漏掉并发写入的授权。
    internal static void LockForUpdate(Store main, long id) =>
        main.Db.Updateable<Tenant>().SetColumns(t => t.Version == t.Version).Where(t => t.Id == id).ExecuteCommand();

    /// <summary>在主库同一事务中软删企业与当前授权，保留授权变更历史。</summary>
    public void Delete(long id)
    {
        TenantRules.Protect(id);
        Main.Atomic(() =>
        {
            LockForUpdate(Main, id);
            var tenant = Main.Get<Tenant>(id);
            var grant = Main.Rows<TenantFeatureGrant>().First(g => g.TenantId == id);
            if (grant != null) Main.Remove(grant);
            AccountDirectoryService.Remove(Main, id);
            Main.Remove(tenant);
            return true;
        });
    }

    /// <summary>更新租户资料和连接配置。</summary>
    public Tenant Update(long id, TenantInput input)
    {
        var t = Main.Get<Tenant>(id);
        bool wasEnabled = Enabled(t);
        Configure(t, input);
        return Save(t, input.Version, wasEnabled);
    }

    // A suspension or a gap in coverage must survive later reactivation or renewal.
    /// <summary>校验版本并保存租户状态。</summary>
    public Tenant Save(Tenant tenant, int? version, bool wasEnabled)
    {
        if (version != null && version != tenant.Version) throw Fault.Conflict();
        // A dedicated database may have been offline during the last schema upgrade.
        if (tenant.TenantType == 2 && !wasEnabled && Enabled(tenant))
        {
            var checks = new StartupChecks(cfg, messages);
            using var lease = checks.AcquireLock(locks);
            checks.Prepare(db.For(tenant), lease.Lost);
        }
        if (!wasEnabled || !Enabled(tenant)) tenant.SessionStamp = Guid.NewGuid().ToString("N");
        var saved = Main.Atomic(() =>
        {
            Main.Save(tenant, version);
            if (!Enabled(tenant)) AccountDirectoryService.Remove(Main, tenant.Id);
            else if (!wasEnabled) AccountDirectoryService.Reconcile(Main, tenant.TenantType == 2 ? db.For(tenant) : Main, tenant.Id);
            return tenant;
        });
        if (wasEnabled && !Enabled(saved)) tickets.Invalidate(tenantId: saved.Id);
        return saved;
    }

    internal Tenant Get(long id) => Main.Get<Tenant>(id);

    internal Tenant Create(TenantInput input) => Create(input, parameters.PasswordLength,
        tenant => features.Apply(tenant.Id, new FeatureInput(input.PackageId, input.GrantedMenuIds, Version: 0), true, true));

    internal Tenant Renew(long id, Renewal input)
    {
        TenantRules.Protect(id);
        if (input.Version == null || input.ExpireTime == null) throw new Fault(ErrorCodes.TenantRenewalInvalid);
        var tenant = Main.Get<Tenant>(id);
        bool wasEnabled = Enabled(tenant);
        SetExpiry(tenant, input.ExpireTime.Value.UtcDateTime);
        return Save(tenant, input.Version, wasEnabled);
    }

    internal Tenant SetStatus(long id, SetStatus input)
    {
        if (input.Status != 1) TenantRules.Protect(id);
        var tenant = Main.Get<Tenant>(id);
        bool wasEnabled = Enabled(tenant);
        tenant.Status = Status(input.Status);
        return Save(tenant, input.Version, wasEnabled);
    }

    internal AdminReset ResetAdmin(long id)
    {
        TenantRules.Protect(id);
        var tenant = Get(id);
        return users.ResetAdministrator(db.For(tenant), tenant.AdminUserId);
    }

    internal Page<ExpiryDelivery> Deliveries(long id, Query query) =>
        ExpiryReminderService.Deliveries(Main, query, x => x.TenantId == id);

    /// <summary>按宿主目录核对全部授权企业。</summary>
    public static bool AllExist(Store main, long[] ids) =>
        ids.Length == 0 || main.Rows<Tenant>().Count(t => ids.Contains(t.Id)) == ids.Length;

    /// <summary>按企业标识查询目录，调用方决定未知标识对应的业务错误。</summary>
    public static Tenant? Find(Store main, long id) => main.Rows<Tenant>().First(t => t.Id == id);
}
