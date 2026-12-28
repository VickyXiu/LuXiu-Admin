namespace LuXiu.Core;

/// <summary>用户与角色的关联。</summary>
[SugarTable("sys_user_role")]
[SugarIndex("uq_sys_user_role", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(RoleId), OrderByType.Asc, true)]
public sealed class UserRole : EntityBaseTenant
{
    /// <summary>用户标识。</summary>
    [SugarColumn(ColumnName = "user_id")]
    public long UserId { get; set; }
    /// <summary>角色标识。</summary>
    [SugarColumn(ColumnName = "role_id")]
    public long RoleId { get; set; }
}
