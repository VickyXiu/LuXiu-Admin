namespace LuXiu.Core;

/// <summary>服务进程、数据库和缓存运行指标。</summary>
/// <param name="DotnetVersion">运行时版本。</param>
/// <param name="MachineName">服务所在主机名。</param>
/// <param name="StartTime">进程启动时间。</param>
/// <param name="UptimeSeconds">进程运行秒数。</param>
/// <param name="WorkingSetBytes">进程工作集字节数。</param>
/// <param name="ManagedMemoryBytes">托管内存字节数。</param>
/// <param name="Gen0Collections">第0代垃圾回收次数。</param>
/// <param name="Gen1Collections">第1代垃圾回收次数。</param>
/// <param name="Gen2Collections">第2代垃圾回收次数。</param>
/// <param name="DatabaseHealthy">数据库是否可用。</param>
/// <param name="CacheMode">缓存运行方式。</param>
/// <param name="CacheHealthy">缓存是否可用。</param>
/// <param name="RedisLatencyMs">Redis响应耗时，单位为毫秒。</param>
public record OpsOverview(string DotnetVersion, string MachineName, DateTime StartTime, double UptimeSeconds,
    double WorkingSetBytes, double ManagedMemoryBytes, int Gen0Collections, int Gen1Collections, int Gen2Collections,
    bool DatabaseHealthy, string CacheMode, bool CacheHealthy, double? RedisLatencyMs);

/// <summary>任务启停请求。</summary>
/// <param name="Status">状态。</param>
/// <param name="Version">乐观锁版本号。</param>
public record TaskStatusInput(int Status, int? Version = null);

/// <summary>在线调度修改，表达式和间隔二选一。</summary>
public record ScheduleInput(int Version, string MisfirePolicy, string? CronExpression = null, int? IntervalMs = null, string? Remark = null);

/// <summary>任务历史条件。</summary>
public sealed class ExecutionQuery : Query
{
    /// <summary>LIVE、ARCHIVE 或 ALL。</summary>
    public string? Source { get; set; }
    /// <summary>执行结果。</summary>
    public string? Result { get; set; }
    /// <summary>运行实例。</summary>
    public string? NodeId { get; set; }
    /// <summary>触发方式。</summary>
    public string? TriggerType { get; set; }
    /// <summary>起始时间。</summary>
    public DateTimeOffset? From { get; set; }
    /// <summary>截止时间。</summary>
    public DateTimeOffset? To { get; set; }
}

/// <summary>宿主提供的运行日志补写和邮件投递操作。</summary>
public interface IHostJobs
{
    /// <summary>消费本机加密日志缓冲。</summary>
    void Replay(CancellationToken stop);
    /// <summary>执行待投递通知。</summary>
    Task Deliver(CancellationToken stop);
}
