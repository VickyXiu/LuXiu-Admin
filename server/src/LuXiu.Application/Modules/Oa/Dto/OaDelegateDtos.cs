using System.ComponentModel.DataAnnotations;

namespace LuXiu.Application;

/// <summary>离岗代理。生效时间为左闭右开的 UTC 区间。</summary>
public sealed record OaDelegateInput([Required] long? AgentId, [Required] DateTime? StartsAt, [Required] DateTime? EndsAt,
    [Required] int? Status, string? Remark, int? Version);
