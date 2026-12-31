using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>组织负责人选择项。</summary>
public record LeaderOption(long Id, string Name, string Account, string OrgName);

/// <summary>账号资料与登录设置。</summary>
/// <param name="Account">登录账号。</param>
/// <param name="RealName">真实姓名。</param>
/// <param name="NickName">昵称。</param>
/// <param name="Phone">联系电话。</param>
/// <param name="Email">电子邮箱。</param>
/// <param name="Avatar">头像地址。</param>
/// <param name="Gender">性别，0未知，1男，2女。</param>
/// <param name="OrgId">组织标识。</param>
/// <param name="PosId">主岗位标识，必填且必须为当前租户的启用岗位。</param>
/// <param name="EmployeeStatus">员工在职状态。</param>
/// <param name="EmploymentType">用工类型。</param>
/// <param name="Status">状态。</param>
/// <param name="RoleIds">已分配角色标识列表。</param>
/// <param name="InitialPassword">新建账号的初始密码，留空时自动生成。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="AccountType">账号类型，999为系统超管，888为租户管理员，777为普通用户。</param>
/// <param name="ExtraOrgIds">附属组织，省略保留，空数组清空。</param>
/// <param name="PosIds">任职岗位。</param>
/// <param name="IsAdmin">企业管理员身份。</param>
/// <param name="JobNum">工号，最多 32 字符。</param>
/// <param name="ManagerUserId">同租户已启用的直属主管账号标识。</param>
/// <param name="JoinDate">入职日期，格式 YYYY-MM-DD。</param>
/// <param name="SortNo">账号排序号，必填。</param>
/// <param name="Remark">备注，最多 500 字符。</param>
/// <param name="LanguageCode">当前租户启用的默认语言代码，留空清除偏好。</param>
public record UserInput(string Account, string RealName, string? NickName = null, string? Phone = null, string? Email = null,
    string? Avatar = null, int? Gender = null, long? OrgId = null, [Required] long? PosId = null, [Required] string? EmployeeStatus = null,
    [Required] string? EmploymentType = null, [Required] int? Status = null, long[]? RoleIds = null, string? InitialPassword = null,
    int? Version = null, int? AccountType = null, long[]? PosIds = null, bool? IsAdmin = null, long[]? ExtraOrgIds = null,
    string? JobNum = null, long? ManagerUserId = null, DateOnly? JoinDate = null, [Required] int? SortNo = null,
    string? Remark = null, string? LanguageCode = null);

/// <summary>账号角色分配请求。</summary>
/// <param name="RoleIds">已分配角色标识列表。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="IsAdmin">企业管理员身份。</param>
public record RoleAssignment(long[]? RoleIds, int? Version, bool? IsAdmin = null);

/// <summary>账号密码重置请求。</summary>
/// <param name="NewPassword">新密码。</param>
public record ResetInput(string? NewPassword = null);

/// <summary>重置后一次性返回的临时密码。</summary>
/// <param name="TemporaryPassword">一次性临时密码。</param>
public record Temporary(string? TemporaryPassword)
{
    /// <summary>本次初始密码的交付状态。</summary>
    public string? Delivery { get; init; }
}
