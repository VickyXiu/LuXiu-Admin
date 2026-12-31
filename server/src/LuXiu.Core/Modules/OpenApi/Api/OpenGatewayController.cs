/// <summary>面向已授权业务应用的签名网关。</summary>
[Route("api/v1/open")]
public sealed class OpenGatewayController(OrganizationService orgs, UserService users) : Api
{
    /// <summary>按应用所属租户分页查询组织。</summary>
    [HttpGet("orgs"), OpenScope("orgs.read")]
    public Result<Page<Organization>> Orgs([FromQuery] Query q) =>
        Send(q.Read(orgs.Visible()
            .WhereIF(q.Status.HasValue, r => r.Status == q.Status)
            .WhereIF(q.Text != "", r => r.Name.Contains(q.Text) || r.Code.Contains(q.Text))));

    /// <summary>按应用所属租户查询账号基本信息，不含登录凭据和联系方式。</summary>
    [HttpGet("users"), OpenScope("users.read")]
    public Result<Page<OpenUser>> Users([FromQuery] Query q)
    {
        var page = q.Read(users.Visible()
            .WhereIF(q.Status.HasValue, r => r.Status == q.Status)
            .WhereIF(q.Text != "", r => r.RealName.Contains(q.Text) || r.Account.Contains(q.Text) || r.JobNum.Contains(q.Text)), "sortNo");
        return Send(new Page<OpenUser>(page.Items.Select(u => new OpenUser(u.Id, u.RealName, u.OrgId, u.Status)).ToList(),
            page.Total, page.PageNumber, page.PageSize));
    }
}
