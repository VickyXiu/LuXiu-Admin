using MapsterMapper;

namespace LuXiu.Core;

/// <summary>部门层级和岗位管理。</summary>
public sealed class OrganizationService(Access access, DictionaryService dictionaries, IEnumerable<IOrganizationLink> links,
    ParameterService settings, IMapper mapper)
{
    private Store Store => access.Current;

    /// <summary>查询当前身份可见的部门。</summary>
    public ISugarQueryable<Organization> Visible(string action = "dept.view")
    {
        var ids = access.VisibleOrgs(action)?.ToList();
        return ids == null ? Store.Rows<Organization>() : Store.Rows<Organization>().Where(x => ids.Contains(x.Id));
    }

    /// <summary>组装部门树。</summary>
    public List<Organization> Tree()
    {
        var action = access.Permissions.Contains("dept.view") ? "dept.view" :
            access.Permissions.Contains("user.manage") ? "user.manage" :
            access.Permissions.Contains("user.view") ? "user.view" : "role.manage";
        var rows = Visible(action).OrderBy(o => o.SortNo).OrderBy(o => o.Id).ToList();
        var index = rows.ToDictionary(o => o.Id);
        var roots = new List<Organization>();
        foreach (var row in rows)
        {
            if (index.TryGetValue(row.ParentId, out var parent)) parent.Children.Add(row);
            else roots.Add(row);
        }
        return roots;
    }

    /// <summary>获取指定可见部门。</summary>
    public Organization Get(long id, string action = "dept.view") => Visible(action).First(x => x.Id == id) ?? throw Fault.Missing();

    internal ISugarQueryable<User> Leaders(string action)
    {
        var enabled = Store.Rows<User>().Where(u => u.Status == 1);
        var ids = access.VisibleOrgs(action)?.ToList();
        if (ids == null) return enabled;
        long self = access.IncludesSelf(action) ? access.User.Id : 0;
        return enabled.Where(u => u.Id == self || ids.Contains(u.OrgId));
    }

    internal Organization Prepare(long? id, OrgInput input, bool plannedParent = false)
    {
        var item = id == null ? new Organization() : Get(id.Value, "dept.manage");
        var parentId = Present(input.ParentId);
        if (parentId == 0 && access.VisibleOrgs("dept.manage") != null && (id == null || item.ParentId != 0)) throw Fault.Denied();
        if (parentId != 0 && !plannedParent)
        {
            var parent = Get(parentId, "dept.manage");
            if (parent.Status != 1 && input.Status == 1) throw new Fault(ErrorCodes.UserOrgDisabled);
            OrganizationRules.CheckChildType(parent.OrgType, Required(input.OrgType));
            var parents = Store.Rows<Organization>().ToList().ToDictionary(o => o.Id, o => o.ParentId);
            OrganizationRules.CheckParent(item.Id, parentId, parents);
        }
        if (!dictionaries.All(false)["org_type"].Any(o => o.Value == input.OrgType)) throw new Fault(ErrorCodes.OrgTypeInvalid);
        if (item.OrgType == "101" && input.OrgType != "101" &&
            Store.Rows<Organization>().Any(o => o.ParentId == item.Id && o.OrgType == "101"))
            throw new Fault(ErrorCodes.OrgTypeInvalid);
        item.ParentId = parentId;
        item.OrgType = Required(input.OrgType);
        item.LeaderUserId = input.LeaderUserId;
        item.LeaderName = input.LeaderUserId is long leaderId
            ? (Leaders("dept.manage").First(u => u.Id == leaderId) ?? throw Fault.Missing()).RealName
            : Optional(input.LeaderName, 64);
        item.Phone = ProfileRules.Phone(input.Phone);
        item.Email = ProfileRules.Email(input.Email);
        item.Code = Key(input.Code);
        item.Name = Required(input.Name, 100);
        item.SortNo = Present(input.SortNo);
        if (id.HasValue && input.Status == 2 && item.Status == 1) CheckDisable(item);
        item.Status = Status(input.Status);
        item.Remark = Optional(input.Remark, 500);
        return item;
    }

    private void CheckDisable(Organization item)
    {
        if (item.ParentId == 0)
            throw new Fault(ErrorCodes.OrgRootProtected);
        if (settings.Policy("org.dept_disable_members") == "1" &&
            (Store.Rows<User>().Any(u => u.OrgId == item.Id && u.Status == 1) || HasActiveAffiliates(item.Id)))
            throw new Fault(ErrorCodes.OrgInUse);
        if (settings.Policy("org.dept_disable_children") == "1" &&
            Store.Rows<Organization>().Any(o => o.ParentId == item.Id && o.Status == 1))
            throw new Fault(ErrorCodes.OrgInUse);
    }

    internal Organization ChangeStatus(long id, int status, int? version)
    {
        var item = Get(id, "dept.manage");
        if (status == 2 && item.Status == 1) CheckDisable(item);
        if (status == 1 && item.ParentId != 0 && Get(item.ParentId, "dept.manage").Status != 1)
            throw new Fault(ErrorCodes.UserOrgDisabled);
        item.Status = Status(status);
        return Store.Save(item, version);
    }

    private bool HasActiveAffiliates(long id)
    {
        var members = Store.Rows<UserOrganization>().Where(x => x.OrgId == id).Select(x => x.UserId).ToList();
        return members.Count > 0 && Store.Rows<User>().Any(u => members.Contains(u.Id) && u.Status == 1);
    }

    /// <summary>校验并保存部门关系。</summary>
    public Organization Save(long? id, OrgInput input)
    {
        var item = Prepare(id, input);
        return id == null ? Store.Add(item) : Store.Save(item, input.Version);
    }

    /// <summary>删除部门。</summary>
    public void Delete(long id)
    {
        var row = Get(id, "dept.manage");
        if (row.ParentId == 0) throw new Fault(ErrorCodes.OrgRootProtected);
        if (Store.Rows<RoleMenu>().Where(x => x.DataScope == 5).ToList().Any(x => x.OrgIds?.Contains(id) == true))
            throw new Fault(ErrorCodes.OrgInUse);
        if (Store.Rows<Organization>().Any(o => o.ParentId == id) || Store.Rows<User>().Any(u => u.OrgId == id)
            || Store.Rows<UserOrganization>().Any(o => o.OrgId == id)
            || Store.Rows<RoleOrg>().Any(o => o.OrgId == id)) throw new Fault(ErrorCodes.OrgInUse);
        row.Code = "deleted-" + row.Id;
        Store.Remove(row);
    }

    /// <summary>保存岗位。</summary>
    public Position Save(long? id, PositionInput input)
    {
        var item = id == null ? new Position() : Store.Get<Position>(id.Value);
        item.Code = Key(input.Code);
        item.Name = Required(input.Name, 100);
        item.SortNo = Present(input.SortNo);
        item.Status = Status(input.Status);
        item.Remark = Optional(input.Remark, 500);
        return id == null ? Store.Add(item) : Store.Save(item, input.Version);
    }

    /// <summary>删除岗位。</summary>
    public void DeletePosition(long id)
    {
        var row = Store.Get<Position>(id);
        if (Store.Rows<User>().Any(u => u.PosId == id) || Store.Rows<UserPosition>().Any(p => p.PosId == id)) throw new Fault(ErrorCodes.PositionInUse);
        row.Code = "deleted-" + row.Id;
        Store.Remove(row);
    }

    internal void Reassign(long from, long to, long? uid)
    {
        if (settings.Policy(uid.HasValue ? "org.transfer_asset_owner" : "org.merge_asset_owner") == "MOVE")
        foreach (var file in Store.Rows<FileObject>().Where(x => x.OrgId == from)
                     .WhereIF(uid.HasValue, x => (x.OwnerUserId ?? x.CreatedBy) == uid).ToList())
        {
            file.OrgId = to;
            Store.Save(file, file.Version);
        }
        foreach (var link in links) link.Move(Store, from, to, uid);
    }

    /// <summary>将非根部门整体并入目标部门。</summary>
    public int Merge(long id, MergeInput input) => Store.Atomic(() =>
    {
        var source = Get(id, "dept.manage");
        var target = Get(input.TargetOrgId, "dept.manage");
        if (source.ParentId == 0) throw new Fault(ErrorCodes.OrgRootProtected);
        if (source.Version != input.Version) throw Fault.Conflict();
        if (target.Status != 1 || source.Status != 1) throw new Fault(ErrorCodes.UserOrgDisabled);
        OrganizationRules.CheckParent(id, target.Id, Store.Rows<Organization>().ToList().ToDictionary(o => o.Id, o => o.ParentId));
        foreach (var child in Store.Rows<Organization>().Where(o => o.ParentId == id).ToList())
        {
            access.CheckRow("dept.manage", child.Id);
            OrganizationRules.CheckChildType(target.OrgType, child.OrgType);
            child.ParentId = target.Id;
            Store.Save(child, child.Version);
        }
        var people = Store.Rows<User>().Where(x => x.OrgId == id).ToList();
        foreach (var person in people)
        {
            person.OrgId = target.Id;
            Store.Save(person, person.Version);
        }
        var primary = Store.Rows<User>().Where(u => u.OrgId == target.Id).Select(u => u.Id).ToList().ToHashSet();
        var linked = Store.Rows<UserOrganization>().Where(x => x.OrgId == target.Id).ToList();
        var occupied = linked.Select(x => x.UserId).ToHashSet();
        foreach (var link in linked.Where(x => primary.Contains(x.UserId)))
            Store.Db.Deleteable<UserOrganization>().Where(x => x.TenantId == Store.TenantId && x.Id == link.Id).ExecuteCommand();
        foreach (var link in Store.Rows<UserOrganization>().Where(x => x.OrgId == id).ToList())
        {
            if (primary.Contains(link.UserId) || occupied.Contains(link.UserId))
                Store.Db.Deleteable<UserOrganization>().Where(x => x.TenantId == Store.TenantId && x.Id == link.Id).ExecuteCommand();
            else
            {
                link.OrgId = target.Id;
                Store.Save(link, link.Version);
            }
        }
        Reassign(id, target.Id, null);
        // 权限引用不自动扩大到目标部门，需先调整相关角色。
        Delete(id);
        return people.Count;
    });

    internal Option[] PositionOptions() => Store.Rows<Position>().Where(x => x.Status == 1)
        .OrderBy(x => x.SortNo).ToList().Select(mapper.Map<Position, Option>).ToArray();

    internal Position PositionDetail(long id) => Store.Get<Position>(id);

    internal Position PositionStatus(long id, StatusChange input)
    {
        var row = PositionDetail(id);
        row.Status = Status(input.Status);
        return Store.Save(row, input.Version);
    }

    internal LeaderOption[] LeaderOptions()
    {
        var action = access.Permissions.Contains("dept.manage") ? "dept.manage" : "user.view";
        var rows = Leaders(action).OrderBy(u => u.RealName).ToList();
        var ids = rows.Select(u => u.OrgId).Distinct().ToList();
        var names = Store.Rows<Organization>().Where(o => ids.Contains(o.Id)).ToList().ToDictionary(o => o.Id, o => o.Name);
        return rows.Select(u => new LeaderOption(u.Id, u.RealName, u.Account, names.GetValueOrDefault(u.OrgId, ""))).ToArray();
    }

    /// <summary>在当前企业内解析组织名称。</summary>
    public static string Name(Store store, long id) => store.Rows<Organization>().First(o => o.Id == id)?.Name ?? "";

    /// <summary>校验授权范围内全部组织的有效状态。</summary>
    public static bool AllEnabled(Store store, long[] ids) =>
        ids.Length == 0 || store.Rows<Organization>().Count(o => o.Status == 1 && ids.Contains(o.Id)) == ids.Length;
}
