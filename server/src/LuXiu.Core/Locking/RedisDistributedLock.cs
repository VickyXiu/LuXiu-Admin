using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using StackExchange.Redis;
using Microsoft.Extensions.Logging;

namespace LuXiu.Core;

/// <summary>按命名空间隔离的 Redis 分布式锁，续期与释放均检查持有者。</summary>
public sealed class RedisDistributedLock(IConnectionMultiplexer connection, IConfiguration config,
    ILogger<RedisDistributedLock> logger, TimeProvider clock) : IDistributedLock
{
    private const int TtlMs = 60_000;
    private const string TakeOverWorker = """
        if redis.call('get', KEYS[1]) ~= ARGV[1] then return 0 end
        redis.call('set', KEYS[1], ARGV[2], 'PX', ARGV[3])
        return 1
        """;

    /// <summary>原子设置带有效期的租约。Redis 故障时拒绝执行任务。</summary>
    public ILockLease? TryAcquire(string resource)
    {
        try { return Acquire(config.RequiredText("Redis:Namespace") + ":lock:" + resource); }
        catch (RedisException) { throw new Fault(ErrorCodes.TaskLockUnavailable); }
    }

    /// <summary>发号节点租约带进程指纹，仅允许接管已确认退出的同机进程。</summary>
    public ILockLease? TryAcquireWorker(string prefix, int workerId) =>
        Acquire($"{config.RequiredText("Redis:Namespace")}:{prefix}:worker:{workerId}", worker: true);

    private ILockLease? Acquire(string key, bool worker = false)
    {
        var owner = Guid.NewGuid().ToString("N");
        if (worker)
        {
            using var process = Process.GetCurrentProcess();
            owner = FormattableString.Invariant($"{owner}|{Environment.MachineName}|{process.Id}|{process.StartTime.ToUniversalTime().Ticks}");
        }
        var redis = connection.GetDatabase();
        if (redis.Execute("SET", key, owner, "NX", "PX", TtlMs).IsNull)
        {
            if (!worker) return null;
            var previous = redis.StringGet(key);
            // 进程检查期间租约可能已过期或易主，只有完整旧值仍匹配时才能替换。
            if (!LocalWorkerExited(previous) ||
                (long)redis.ScriptEvaluate(TakeOverWorker, [key], [previous, owner, TtlMs]) != 1) return null;
        }
        return new Lease(redis, key, owner, logger, clock);
    }

    private static bool LocalWorkerExited(RedisValue owner)
    {
        if (owner.IsNullOrEmpty) return false;
        var parts = owner.ToString().Split('|', 5);
        if (parts.Length != 4 || string.IsNullOrWhiteSpace(parts[0]) ||
            !string.Equals(parts[1], Environment.MachineName, StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var pid) || pid <= 0 ||
            !long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks <= 0 || ticks > DateTime.MaxValue.Ticks) return false;

        try
        {
            Process process;
            try { process = Process.GetProcessById(pid); }
            catch (ArgumentException) { return true; } // 已不存在该 PID。
            using (process)
                return process.HasExited || process.StartTime.ToUniversalTime().Ticks != ticks;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException
                                   or UnauthorizedAccessException or IOException)
        {
            // 权限不足或无法读取启动时间均不能证明原持有者已经退出。
            return false;
        }
    }

    private sealed class Lease : ILockLease
    {
        private const string Renew = "if redis.call('get',KEYS[1]) == ARGV[1] then return redis.call('pexpire',KEYS[1],ARGV[2]) end return 0";
        private const string Release = "if redis.call('get',KEYS[1]) == ARGV[1] then return redis.call('del',KEYS[1]) end return 0";
        private readonly IDatabase redis;
        private readonly RedisKey[] keys;
        private readonly string owner;
        private readonly ILogger logger;
        private readonly CancellationTokenSource lost = new();
        private readonly ITimer timer;
        private readonly object sync = new();
        private bool disposed;
        public CancellationToken Lost => lost.Token;

        public Lease(IDatabase redis, string key, string owner, ILogger logger, TimeProvider clock)
        {
            this.redis = redis;
            keys = [key];
            this.owner = owner;
            this.logger = logger;
            var interval = TimeSpan.FromMilliseconds(TtlMs / 3);
            timer = clock.CreateTimer(Extend, null, interval, interval);
        }

        private void Extend(object? state)
        {
            lock (sync)
            {
                if (disposed || lost.IsCancellationRequested) return;
                // 超时不能确认脚本是否执行。用同一持有者再核验一次，绝不重新抢锁。
                for (var attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        if ((long)redis.ScriptEvaluate(Renew, keys, [owner, TtlMs]) == 1) return;
                        break;
                    }
                    catch (TimeoutException) when (attempt == 0)
                    {
                        logger.LogWarning("Redis lease renewal timed out, retrying once");
                    }
                    catch (Exception ex) when (ex is RedisException or TimeoutException)
                    {
                        logger.LogWarning("Redis lease renewal failed");
                        break;
                    }
                }
                lost.Cancel();
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                timer.Dispose();
                lost.Dispose();
                try { redis.ScriptEvaluate(Release, keys, [owner]); }
                catch (Exception ex) when (ex is RedisException or TimeoutException)
                {
                    logger.LogWarning("Redis lease deferred to automatic expiry");
                }
            }
        }
    }
}
