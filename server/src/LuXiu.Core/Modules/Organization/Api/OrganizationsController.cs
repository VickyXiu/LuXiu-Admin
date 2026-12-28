/// <summary>组织与岗位接口。</summary>
[Route("api/v1")]
public sealed partial class OrganizationsController(Organizations orgs, Access access, ManagementLists lists) : Api
{
    private Store Current => access.Current;

    /// <summary>分页查询可见组织。</summary>
    [HttpGet("orgs"), RequirePermission("dept.view", "dept.manage")]
    public Result<Page<Organization>> List([FromQuery] Query q)
        => Send(lists.OrganizationRows(q));

    /// <summary>获取当前数据范围内的组织树。</summary>
    [HttpGet("orgs/tree"), RequirePermission("dept.view", "dept.manage", "user.view", "user.manage", "role.manage")]
    public Result<List<Organization>> Tree() => Send(orgs.Tree());

    /// <summary>查看组织详情。</summary>
    [HttpGet("orgs/{id:long}"), RequirePermission("dept.view", "dept.manage")]
    public Result<Organization> Detail(long id) => Send(orgs.Get(id));

    /// <summary>新增组织。</summary>
    [HttpPost("orgs"), RequirePermission("dept.manage")]
    public Result<Organization> AddOrg(OrgInput input) => Send(orgs.Save(null, input));

    /// <summary>编辑组织及上级关系。</summary>
    [HttpPut("orgs/{id:long}"), RequirePermission("dept.manage")]
    public Result<Organization> EditOrg(long id, OrgInput input) => Send(orgs.Save(id, input));

    /// <summary>启用或停用组织。</summary>
    [HttpPut("orgs/{id:long}/status"), RequirePermission("dept.manage")]
    public Result<Organization> OrgStatus(long id, StatusChange input)
    {
        return Send(orgs.ChangeStatus(id, input.Status, input.Version));
    }

    /// <summary>删除组织。</summary>
    [HttpDelete("orgs/{id:long}"), RequirePermission("dept.manage")]
    public Result<bool> DeleteOrg(long id)
    {
        orgs.Delete(id);
        return Done();
    }

    /// <summary>分页查询岗位。</summary>
    [HttpGet("positions"), RequirePermission("position.view", "position.manage")]
    public Result<Page<Position>> Positions([FromQuery] Query q)
        => Send(lists.PositionRows(q));

    /// <summary>列出可选岗位。</summary>
    [HttpGet("positions/options"), RequirePermission("position.view", "position.manage", "user.view", "user.manage")]
    public Result<Option[]> PositionOptions() => Send(Current.Rows<Position>().Where(x => x.Status == 1)
        .OrderBy(x => x.SortNo).ToList().Select(x => new Option(x.Id, x.Code, x.Name)).ToArray());

    /// <summary>查看岗位详情。</summary>
    [HttpGet("positions/{id:long}"), RequirePermission("position.view", "position.manage")]
    public Result<Position> PositionDetail(long id) => Send(Current.Get<Position>(id));

    /// <summary>新增岗位。</summary>
    [HttpPost("positions"), RequirePermission("position.manage")]
    public Result<Position> AddPosition(PositionInput input) => Send(orgs.Save(null, input));

    /// <summary>编辑岗位。</summary>
    [HttpPut("positions/{id:long}"), RequirePermission("position.manage")]
    public Result<Position> EditPosition(long id, PositionInput input) => Send(orgs.Save(id, input));

    /// <summary>启用或停用岗位。</summary>
    [HttpPut("positions/{id:long}/status"), RequirePermission("position.manage")]
    public Result<Position> PositionStatus(long id, StatusChange input)
    {
        var row = Current.Get<Position>(id);
        row.Status = Status(input.Status);
        return Send(Current.Save(row, input.Version));
    }

    /// <summary>删除岗位。</summary>
    [HttpDelete("positions/{id:long}"), RequirePermission("position.manage")]
    public Result<bool> DeletePosition(long id)
    {
        orgs.DeletePosition(id);
        return Done();
    }

    /// <summary>合并组织并调整关联资源。</summary>
    [HttpPost("orgs/{id:long}/merge"), RequirePermission("dept.manage")]
    public Result<MemberResult> Merge(long id, MergeInput input) => Send(new MemberResult(orgs.Merge(id, input)));
}
