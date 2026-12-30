namespace LuXiu.Core;

/// <summary>调用批次内的单条处理结果。</summary>
[SugarTable("sys_open_api_call_item")]
[SugarIndex("uq_open_call_item", nameof(TenantId), OrderByType.Asc, nameof(CallId), OrderByType.Asc, nameof(ItemNo), OrderByType.Asc, true)]
public sealed class OpenCallItem : EntityBaseTenant
{
    /// <summary>调用标识。</summary>
    [SugarColumn(ColumnName = "call_id")]
    public long CallId { get; set; }
    /// <summary>项序号。</summary>
    [SugarColumn(ColumnName = "item_no")]
    public int ItemNo { get; set; }
    /// <summary>业务记录标识。</summary>
    [SugarColumn(ColumnName = "resource_id")]
    public long ResourceId { get; set; }
    /// <summary>调用批次处理的资源类型名称。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? ResourceType { get; set; }
    /// <summary>当前账号可查看的资源名称。</summary>
    [SugarColumn(IsIgnore = true)]
    public string? ResourceName { get; set; }
    /// <summary>处理结果。</summary>
    [SugarColumn(ColumnName = "status_code")]
    public int StatusCode { get; set; }
    /// <summary>错误码。</summary>
    [SugarColumn(ColumnName = "error_code", Length = 80)]
    public string ErrorCode { get; set; } = "";
}
