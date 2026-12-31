using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>组织资料与上级关系。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="ParentId">上级节点标识。</param>
/// <param name="OrgType">组织类型。</param>
/// <param name="SortNo">排序号。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="LeaderUserId">负责人账号标识。</param>
/// <param name="LeaderName">负责人。</param>
/// <param name="Phone">电话。</param>
/// <param name="Email">邮箱。</param>
public record OrgInput(string Code, string Name, [Required] long? ParentId = null, [Required] string? OrgType = null, [Required] int? SortNo = null,
    [Required] int? Status = null, string? Remark = null, int? Version = null,
    string? LeaderName = null, string? Phone = null, string? Email = null, long? LeaderUserId = null);

/// <summary>岗位资料。</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="SortNo">排序号。</param>
/// <param name="Status">状态。</param>
/// <param name="Remark">备注。</param>
/// <param name="Version">乐观锁版本号。</param>
public record PositionInput(string Code, string Name, [Required] int? SortNo = null, [Required] int? Status = null, string? Remark = null, int? Version = null);

/// <summary>合并目标与源组织版本。</summary>
public record MergeInput(long TargetOrgId, int Version);

/// <summary>批量调动的成员及目标组织。</summary>
public record TransferInput(long[] UserIds, long TargetOrgId);

/// <summary>按标识、编码和名称选择的候选项。</summary>
/// <param name="Id">唯一标识，接口以十进制字符串传输。</param>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
public record Option(long Id, string Code, string Name);
