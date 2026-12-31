namespace LuXiu.Core;

/// <summary>维护主库账号目录。查询只访问命中的数据域，最终身份和密码仍以归属库为准。</summary>
public sealed class AccountDirectoryService(Database db)
{
    private static string Normalize(string value) => value.Trim().ToLowerInvariant();

    private static AccountDirectory Project(User user) => new()
    {
        TenantId = user.TenantId, UserId = user.Id, Account = Normalize(user.Account),
        Email = Normalize(user.Email), Phone = user.Phone.Trim()
    };

    private static void Write(Store main, AccountDirectory row, AccountDirectory? previous)
    {
        if (previous == null)
        {
            row.Id = Yitter.IdGenerator.YitIdHelper.NextId();
            main.Db.Insertable(row).ExecuteCommand();
        }
        else if (row.Account != previous.Account || row.Email != previous.Email || row.Phone != previous.Phone)
        {
            row.Id = previous.Id;
            main.Db.Updateable(row).ExecuteCommand();
        }
    }

    internal static void AddAdministrator(Store main, Tenant tenant, User user)
    {
        if (Enabled(tenant)) Write(main, Project(user), null);
    }

    internal static void Remove(Store main, long owner) =>
        main.Db.Deleteable<AccountDirectory>().Where(x => x.TenantId == owner).ExecuteCommand();

    // 共享库沿用用户写入事务。独立库提交后重新读取已提交的投影，不使用可能已被展示层脱敏的对象。
    internal static void Synchronize(Store store, long userId)
    {
        var main = Equals(store.Db.CurrentConnectionConfig.ConfigId, Store.MainConfigId) ? store : store.Global;
        var owner = store.Owner;
        var existing = main.Rows<AccountDirectory>().First(x => x.TenantId == owner && x.UserId == userId);
        var active = owner == Store.System || main.Rows<Tenant>().First(t => t.Id == owner) is { } tenant && Enabled(tenant);
        var current = active ? UserService.RoutingAccounts(store, owner, userId).SingleOrDefault() : null;
        if (current != null) Write(main, Project(current), existing);
        else if (existing != null) main.Db.Deleteable<AccountDirectory>().Where(x => x.Id == existing.Id).ExecuteCommand();
    }

    // 启动和重新启用时按归属核对差集，已一致的行不写入。独立库先完成自动建表，再执行本方法。
    internal static void Reconcile(Store main, Store physical, long owner)
    {
        var existing = main.Rows<AccountDirectory>().Where(x => x.TenantId == owner).ToList().ToDictionary(x => x.UserId);
        foreach (var user in UserService.RoutingAccounts(physical, owner))
        {
            existing.Remove(user.Id, out var previous);
            Write(main, Project(user), previous);
        }
        foreach (var ids in existing.Keys.Chunk(500))
            main.Db.Deleteable<AccountDirectory>().Where(x => x.TenantId == owner && ids.Contains(x.UserId)).ExecuteCommand();
    }

    private IEnumerable<(IWorkspace Tenant, AccountDirectory Route)> Routes(string key, long? owner, IWorkspace? target)
    {
        if (key.Length is 0 or > 128) yield break;
        var routes = db.Main.Rows<AccountDirectory>().Where(x => x.Account == key || x.Email == key)
            .WhereIF(owner.HasValue, x => x.TenantId == owner).ToList();
        var ids = routes.Select(x => x.TenantId).Where(id => id != Store.System).Distinct().ToArray();
        var tenants = target != null || ids.Length == 0 ? [] : db.Main.Rows<Tenant>()
            .Where(t => ids.Contains(t.Id) && t.Status == 1).ToList().ToDictionary(t => t.Id);
        foreach (var route in routes.OrderBy(x => x.TenantId))
        {
            var tenant = target ?? (route.TenantId == Store.System
                ? db.Workspace(Store.System) : tenants.GetValueOrDefault(route.TenantId));
            if (tenant == null || !Enabled(tenant)) continue;
            yield return (tenant, route);
        }
    }

    private User? Resolve(IWorkspace tenant, AccountDirectory route, string key)
    {
        var user = UserService.LoginAccount(db.For(tenant), route.UserId);
        if (user == null || user.TenantId != tenant.Id || (tenant.Id == Store.System) != (user.AccountType == 999)) return null;
        return Normalize(user.Account) == key || Normalize(user.Email) == key ? user : null;
    }

    internal IEnumerable<(IWorkspace Tenant, User User)> Candidates(string account, IWorkspace? target)
    {
        var key = Normalize(account);
        foreach (var (tenant, route) in Routes(key, target?.Id, target))
            if (Resolve(tenant, route, key) is { } user) yield return (tenant, user);
    }

    internal (Tenant Tenant, User User)? Recovery(string account, Tenant? bound, long? owner)
    {
        if (string.IsNullOrWhiteSpace(account) || bound != null && owner.HasValue && owner != bound.Id) return null;
        var key = Normalize(account);
        // 先在主库排除歧义。无匹配、宿主和同名多企都不打开任何独立业务库。
        var routes = Routes(key, bound?.Id ?? owner, bound).Where(x => x.Tenant is Tenant).Take(2).ToArray();
        if (routes.Length != 1 || routes[0].Tenant is not Tenant tenant) return null;
        var user = Resolve(tenant, routes[0].Route, key);
        return user == null ? null : (tenant, user);
    }
}
