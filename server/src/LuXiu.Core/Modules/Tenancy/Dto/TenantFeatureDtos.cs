using System.ComponentModel.DataAnnotations;

namespace LuXiu.Core;

/// <summary>套餐仅管理功能集合，不限制账号数量和存储容量。</summary>
public record PackageInput(string Code, string Name, long[] MenuIds, [Required] int? Status = null, string? Remark = null, int? Version = null);

/// <summary>企业授权变更，省略自定义集合时采用套餐快照。</summary>
public record FeatureInput(long? PackageId = null, long[]? GrantedMenuIds = null, string? Remark = null,
    string? Reason = null, int? Version = null)
{
    /// <summary>预演时看到的套餐版本。</summary>
    public int? PackageVersion { get; init; }
    /// <summary>预演时确认的撤销范围。</summary>
    public long[]? ConfirmedRemovedMenuIds { get; init; }
}

/// <summary>授权差异与角色、用户影响。</summary>
public record GrantImpact(int Version, int? PackageVersion, long[] AddedMenuIds, long[] RemovedMenuIds, int AffectedRoles, int AffectedUsers);

/// <summary>同步已绑定企业。</summary>
public record PackageSync(int Version, string? Reason);

/// <summary>专用管理员临时密码，仅返回一次。</summary>
public record AdminReset(long UserId, string Account, string TemporaryPassword);
