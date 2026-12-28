namespace LuXiu.Core;

/// <summary>平台功能套餐、企业授权及历史。</summary>
public sealed class TenantFeatures(Database db, Access access)
{
    private Store Main => db.Main;
    private List<Menu> Available => Access.EnabledMenus(Main, false);

    /// <summary>获取可分配给企业的菜单树。</summary>
    public List<Menu> Menus()
    {
        var children = Available.ToLookup(m => m.ParentId);
        List<Menu> Tree(long parent)
        {
            var rows = children[parent].ToList();
            foreach (var row in rows) row.Children = Tree(row.Id);
            return rows;
        }
        return Tree(0);
    }

    /// <summary>按名称、编码和状态查询套餐。</summary>
    public Page<TenantPackage> List(Query q) => q.Read(Main.Rows<TenantPackage>()
        .WhereIF(q.Status.HasValue, t => t.Status == q.Status)
        .WhereIF(q.Text != "", t => t.Code.Contains(q.Text) || t.Name.Contains(q.Text)));

    /// <summary>保存功能包，不覆盖已分配的企业授权快照。</summary>
    public TenantPackage Save(long? id, PackageInput input)
    {
        var row = id.HasValue ? Main.Get<TenantPackage>(id.Value) : new TenantPackage();
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Status = Status(input.Status);
        row.Remark = Optional(input.Remark, 500);
        row.MenuIds = FeaturePolicy.Normalize(input.MenuIds, Available);
        return id.HasValue ? Main.Save(row, input.Version) : Main.Add(row);
    }

    private TenantPackage LockPackage(long id)
    {
        Main.Db.Updateable<TenantPackage>().SetColumns(x => x.Version == x.Version).Where(x => x.Id == id).ExecuteCommand();
        return Main.Get<TenantPackage>(id);
    }

    // 停用企业仍保留授权，已删除或不存在的企业不占用套餐。
    private ISugarQueryable<TenantFeatureGrant> PackageGrants(long id) =>
        Main.Rows<TenantFeatureGrant>().Where(g => g.PackageId == id &&
            SqlFunc.Subqueryable<Tenant>().Where(t => t.Id == g.TenantId && !t.IsDeleted).Any());

    /// <summary>拒绝删除仍被企业引用的套餐。</summary>
    public void Delete(long id) => Main.Atomic(() =>
    {
        var row = LockPackage(id);
        if (PackageGrants(id).Any()) throw new Fault(ErrorCodes.PackageInUse);
        row.Code = "#deleted-" + id;
        Main.Remove(row);
        return true;
    });

    /// <summary>没有授权记录时返回空授权集合。</summary>
    public TenantFeatureGrant Detail(long id)
    {
        if (id == Store.Platform) throw Fault.Denied();
        Main.Get<Tenant>(id);
        return Main.Rows<TenantFeatureGrant>().First(g => g.TenantId == id) ??
            new TenantFeatureGrant { TenantId = id, GrantedMenuIds = [] };
    }

    /// <summary>在同一事务中更新功能集合并写入变更记录。</summary>
    public TenantFeatureGrant Grant(long id, FeatureInput input) => Apply(id, input, false);

    internal TenantFeatureGrant Apply(long id, FeatureInput input, bool packageOperation, bool creating = false) => Main.Atomic(() =>
    {
        var package = input.PackageId is long pid ? LockPackage(pid) : null;
        if (package is { Status: not 1 }) throw new Fault(ErrorCodes.PackageInactive);
        TenantService.LockForUpdate(Main, id);
        var row = Detail(id);
        if (row.Version != input.Version || input.PackageVersion.HasValue && package?.Version != input.PackageVersion) throw Fault.Conflict();
        var before = row.GrantedMenuIds;
        var selected = input.GrantedMenuIds ?? package?.MenuIds ?? throw new Fault(ErrorCodes.FeatureInvalid);
        if (creating && selected.Length == 0) throw new Fault(ErrorCodes.FeatureInvalid);
        row.GrantedMenuIds = FeaturePolicy.Normalize(selected, Available);
        if (!packageOperation && !(input.ConfirmedRemovedMenuIds ?? []).ToHashSet().SetEquals(before.Except(row.GrantedMenuIds)))
            throw new Fault(ErrorCodes.GrantReviewRequired);
        row.PackageId = input.PackageId;
        row.Remark = Optional(input.Remark, 500);
        if (row.Id == 0) { row.Version = 1; Main.Add(row); }
        else Main.Save(row, input.Version);
        Main.Add(new TenantFeatureGrantHistory
        {
            Id = Yitter.IdGenerator.YitIdHelper.NextId(), CreatedAt = DateTime.UtcNow, TenantId = id,
            OperatorId = access.Origin.Id, OperatorName = access.Origin.RealName, PackageId = row.PackageId,
            BeforeMenuIds = before, AfterMenuIds = row.GrantedMenuIds, Reason = Optional(input.Reason ?? input.Remark, 500)
        });
        if (!creating)
        {
            var tenant = Main.Get<Tenant>(id);
            var target = db.For(tenant);
            // 共享库的授权和菜单必须在同一写事务内提交。
            var writer = tenant.TenantType == 2 ? target : Main;
            writer.Atomic(() =>
            {
                new TenantSnapshot(Main, writer, id).SyncMenus(target, row);
                return true;
            });
        }
        return row;
    });

    /// <summary>按时间倒序查询企业授权变更历史。</summary>
    public Page<TenantFeatureGrantHistory> History(long id, Query query)
    {
        Main.Get<Tenant>(id);
        query.SortOrder ??= "desc";
        return query.Read(Main.Rows<TenantFeatureGrantHistory>().Where(g => g.TenantId == id), "createdAt");
    }
    /// <summary>预演授权差异，不保存。</summary>
    public GrantImpact Preview(long id, FeatureInput input)
    {
        var current = Detail(id);
        var package = input.PackageId is long pid ? Main.Get<TenantPackage>(pid) : null;
        if (package is { Status: not 1 }) throw new Fault(ErrorCodes.PackageInactive);
        var next = FeaturePolicy.Normalize(input.GrantedMenuIds ?? package?.MenuIds ?? throw new Fault(ErrorCodes.FeatureInvalid), Available);
        var removed = current.GrantedMenuIds.Except(next).ToArray();
        var added = next.Except(current.GrantedMenuIds).ToArray();
        var changed = removed.Concat(added).ToArray();
        var store = db.For(Main.Get<Tenant>(id));
        var codes = Available.Where(m => changed.Contains(m.Id)).Select(m => m.Code).ToHashSet();
        var localIds = store.Rows<Menu>().ToList().Where(m => codes.Contains(m.Code)).Select(m => m.Id).ToArray();
        var roles = store.Rows<RoleMenu>().Where(m => localIds.Contains(m.MenuId)).Select(m => m.RoleId).ToList().Distinct().ToArray();
        var users = store.Rows<UserRole>().Where(m => roles.Contains(m.RoleId)).Select(m => m.UserId).ToList().Distinct().Count();
        return new(current.Version, package?.Version, added, removed, roles.Length, users);
    }

    /// <summary>按已确认的套餐版本同步全部绑定企业并写历史。</summary>
    public MemberResult Sync(long id, PackageSync input) => Main.Atomic(() =>
    {
        var package = LockPackage(id);
        if (package.Version != input.Version) throw Fault.Conflict();
        if (package.Status != 1) throw new Fault(ErrorCodes.PackageInactive);
        var count = 0;
        foreach (var grant in PackageGrants(id).OrderBy(g => g.TenantId).ToList())
        {
            if (grant.GrantedMenuIds.SequenceEqual(package.MenuIds)) continue;
            Apply(grant.TenantId, new FeatureInput(id, null, grant.Remark, input.Reason, grant.Version), true);
            count++;
        }
        return new MemberResult(count);
    });
}
