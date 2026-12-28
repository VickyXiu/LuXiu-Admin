namespace LuXiu.Core;

/// <summary>导出当前筛选条件下全部可见行，忽略分页。</summary>
public sealed class ExportQuery : AuditQuery
{
    /// <summary>显式申请完整地址，要求独立披露权限。</summary>
    public bool FullIp { get; set; }
    /// <summary>文件格式，默认 xlsx。</summary>
    public string? Format { get; set; }
    /// <summary>组织标识。</summary>
    public long? OrgId { get; set; }
    /// <summary>岗位标识。</summary>
    public long? PosId { get; set; }
    /// <summary>角色标识。</summary>
    public long? RoleId { get; set; }
    /// <summary>任职状态。</summary>
    public string? EmployeeStatus { get; set; }
    /// <summary>企业到期分组。</summary>
    public string? ExpiryBucket { get; set; }
    /// <summary>字典类型。</summary>
    public long? DictTypeId { get; set; }
    /// <summary>字典归属。</summary>
    public string? OwnerScope { get; set; }
    /// <summary>参数分组。</summary>
    public string? GroupCode { get; set; }
}
