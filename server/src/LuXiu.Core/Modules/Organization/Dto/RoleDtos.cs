using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>角色权限与数据范围配置。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="DataScope">角色数据范围。</param>
/// <param name="MenuIds">授权菜单标识列表。</param>
/// <param name="CustomOrgIds">自定义数据范围的组织标识列表。</param>
/// <param name="SortNo">排序号。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="PermissionCodes">权限码列表。</param>
/// <param name="PermissionScopes">逐权限数据范围。</param>
public record RoleInput(string Code, string Name, [Required] int? DataScope = null, long[]? MenuIds = null, long[]? CustomOrgIds = null,
    [Required] int? SortNo = null, [Required] int? Status = null, string? Remark = null, int? Version = null, string[]? PermissionCodes = null,
    PermissionScope[]? PermissionScopes = null);

/// <summary>单项权限范围，未单独配置时继承角色范围。</summary>
public record PermissionScope(string PermissionCode, int DataScope, long[]? CustomOrgIds = null);

/// <summary>本次批量调整的成员标识。</summary>
public record RoleMemberInput(long[] UserIds);

/// <summary>实际更新成员数量。</summary>
public record MemberResult(int UpdatedCount);
