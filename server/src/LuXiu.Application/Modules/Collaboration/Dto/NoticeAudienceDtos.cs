namespace LuXiu.Application;

/// <summary>公告受众组织选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="ParentId">上级节点标识。</param>
/// <param name="Name">名称。</param>
public record AudienceOrg(long Id, long ParentId, string Name);

/// <summary>公告受众账号选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="RealName">真实姓名。</param>
/// <param name="OrgName">组织名称。</param>
public record AudienceUser(long Id, string RealName, string OrgName);

/// <summary>当前租户可选的公告受众。</summary>
/// <param name="Orgs">可选组织。</param>
/// <param name="Roles">角色列表。</param>
/// <param name="Users">用户选项。</param>
public record AudienceOptions(List<AudienceOrg> Orgs, List<Option> Roles, List<AudienceUser> Users);
