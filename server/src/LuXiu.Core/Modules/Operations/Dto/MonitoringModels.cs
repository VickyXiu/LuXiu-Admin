namespace LuXiu.Core;

/// <summary>公开健康检查，不含主机、密钥或网络地址。</summary>
public record HealthReport(string Status, bool Database, bool Redis, double UptimeSeconds, DateTime CheckedAt);

/// <summary>业务缓存分组统计。</summary>
public record CacheGroup(string GroupCode, string Name, int KeyCount, bool Clearable, string Status);

/// <summary>指定可清理的缓存分组编码。</summary>
public record ClearGroup(string GroupCode);

/// <summary>实际移除的缓存条目数。</summary>
public record ClearSummary(int DeletedCount);

/// <summary>接口请求方式、路径、用途及要求的权限。</summary>
public record InterfaceItem(string Method, string Path, string Summary, string[] Permissions);

/// <summary>控制器下的在线接口清单。</summary>
public record InterfaceGroup(string Group, InterfaceItem[] Items);

/// <summary>从宿主已注册的接口文档读取运行时契约。</summary>
public interface IInterfaceDocs
{
    /// <summary>按控制器分组读取接口及其授权元数据。</summary>
    InterfaceGroup[] Read(bool english);
}

/// <summary>不携带原始键名的缓存摘要。</summary>
public record CacheKeyItem(string Id, string GroupCode, string Name, string Type, long? SizeBytes, long? TtlSeconds, bool Clearable);
/// <summary>单条缓存脱敏概览。</summary>
public record CacheKeyDetail(CacheKeyItem Key, string MaskedValue);
/// <summary>Redis 命令耗时，单位微秒。</summary>
public record CacheCommandStat(string Name, long Calls, long Usec, double UsecPerCall);
/// <summary>当前连接实例的缓存统计。不可用的指标为空。</summary>
public record CacheSummary(string Mode, long? Hits, long? Misses, double? HitRatio, long? UsedMemoryBytes,
    long? MaxMemoryBytes, double? MemoryUsageRatio, double? MemoryFragmentationRatio, CacheCommandStat[] CommandStats);
/// <summary>缓存检索条件。</summary>
public sealed class CacheQuery : Query
{
    /// <summary>白名单分组。</summary>
    public string? GroupCode { get; set; }
}

/// <summary>数据库慢操作脱敏样本，不含 SQL 文本、参数和连接信息。</summary>
public record SlowSample(string Operation, double DurationMs, DateTime OccurredAt, string? TraceId);
/// <summary>进程性能与依赖状态。</summary>
public record Performance(OpsOverview Overview, int CpuCount, double ProcessorSeconds, int ThreadCount,
    long DiskAvailableBytes, long PendingWorkItems, double DatabaseRoundTripMs, SlowSample[] SlowQueries);
/// <summary>实例心跳与任务联查入口。</summary>
public record InstanceStatus(string NodeId, DateTime LastSeenAt, bool Online, long[] TaskIds, Performance? Metrics)
{
    /// <summary>按任务标识顺序返回当前租户的任务名称。</summary>
    public InstanceTask[] Tasks { get; init; } = [];
}
/// <summary>实例执行过的任务及其本地化名称。</summary>
public record InstanceTask(long TaskId, string TaskName);
/// <summary>按物理列和实体属性推断的关联。</summary>
public record EntityLink(string Column, string RelatedTable);
/// <summary>数据库与登记实体的结构比对。</summary>
public record TableDiff(string TableName, string? Entity, bool Exists, ColumnMetadata[] Columns,
    string[] MissingColumns, string[] ExtraColumns, EntityLink[] Relations);
