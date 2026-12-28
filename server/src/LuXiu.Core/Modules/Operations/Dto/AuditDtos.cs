namespace LuXiu.Core;

/// <summary>按操作人、类别和时间筛选审计日志的条件。</summary>
public class AuditQuery : Query
{
    /// <summary>在线 LIVE、历史 ARCHIVE 或全部 ALL。</summary>
    public string? Source { get; set; }
    /// <summary>成功或失败。</summary>
    public bool? Success { get; set; }
    /// <summary>请求所属域 PLATFORM 或 TENANT。</summary>
    public string? Realm { get; set; }
    /// <summary>执行实例。</summary>
    public string? InstanceId { get; set; }
    /// <summary>异常类别。</summary>
    public string? ExceptionType { get; set; }
    /// <summary>请求路径片段。</summary>
    public string? RequestPath { get; set; }
    /// <summary>HTTP 状态码。</summary>
    public int? StatusCode { get; set; }
    /// <summary>日志类别。</summary>
    public string? LogType { get; set; }
    /// <summary>租户标识。</summary>
    public long? TenantId { get; set; }
    /// <summary>操作账号。</summary>
    public string? OperatorAccount { get; set; }
    /// <summary>操作类型。</summary>
    public string? Action { get; set; }
    /// <summary>用于日志联查的请求追踪标识。</summary>
    public string? TraceId { get; set; }
    /// <summary>起始时间。</summary>
    public DateTimeOffset? From { get; set; }
    /// <summary>结束时间。</summary>
    public DateTimeOffset? To { get; set; }
}

/// <summary>同一追踪标识下的审计与调用记录。</summary>
/// <param name="TraceId">用于日志联查的请求追踪标识。</param>
/// <param name="Logs">关联审计日志。</param>
/// <param name="Calls">开放接口调用记录。</param>
public record AuditTrail(string TraceId, List<AuditLog> Logs, List<OpenApiCallLog> Calls)
{
    /// <summary>按日志类型分组的审计记录。</summary>
    public Dictionary<string, List<AuditLog>> Groups => Logs.GroupBy(x => x.LogType!).ToDictionary(g => g.Key, g => g.ToList());
    /// <summary>任务执行明细。</summary>
    public List<ScheduledTaskLog> Tasks { get; init; } = [];
}

/// <summary>单次授权披露的来源地址。</summary>
public record AuditAddress(string Ip);
