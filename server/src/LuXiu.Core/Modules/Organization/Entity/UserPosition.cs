namespace LuXiu.Core;

/// <summary>账号兼岗，主岗位由账号表维护。</summary>
[SugarTable("sys_user_position")]
[SugarIndex("uq_user_position", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(PosId), OrderByType.Asc, true)]
public sealed class UserPosition : EntityBaseTenant
{
    /// <summary>账号标识。</summary>
    [SugarColumn(ColumnName = "user_id")] public long UserId { get; set; }
    /// <summary>兼任岗位。</summary>
    [SugarColumn(ColumnName = "pos_id")] public long PosId { get; set; }
}
