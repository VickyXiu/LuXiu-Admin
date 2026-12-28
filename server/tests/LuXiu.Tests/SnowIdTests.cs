using System.Diagnostics;
using System.Reflection;
using LuXiu.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;
using Xunit;
using Yitter.IdGenerator;

public class SnowIdTests
{
    private static IConfigurationRoot Layout(int worker, int bits, int sequence, string prefix = "snowid") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SnowId:WorkerId"] = worker.ToString(),
            ["SnowId:WorkerIdBitLength"] = bits.ToString(),
            ["SnowId:SeqBitLength"] = sequence.ToString(),
            ["SnowId:WorkerPrefix"] = prefix
        }).Build();

    [Theory]
    [InlineData(0, 1, 3)]
    [InlineData(1, 1, 21)]
    [InlineData(63, 6, 6)]
    [InlineData(32767, 15, 7)]
    public void ValidLayoutsIncludeBoundaryWorkers(int worker, int bits, int sequence)
    {
        var settings = SnowIdSettings.Read(Layout(worker, bits, sequence));
        Assert.Equal(new SnowIdSettings(worker, bits, sequence, "snowid"), settings);
    }

    [Theory]
    [InlineData(-1, 6, 6)]
    [InlineData(64, 6, 6)]
    [InlineData(32768, 15, 3)]
    [InlineData(0, 0, 6)]
    [InlineData(0, 16, 6)]
    [InlineData(0, 1, 2)]
    [InlineData(0, 1, 22)]
    [InlineData(0, 15, 8)]
    public void InvalidLayoutsRejectStartup(int worker, int bits, int sequence) =>
        Assert.Throws<InvalidOperationException>(() => SnowIdSettings.Read(Layout(worker, bits, sequence)));

    [Theory]
    [InlineData(" ")]
    [InlineData("tenant:worker")]
    [InlineData("dict")]
    public void LeasePrefixCannotBeBlankOrOverlapCacheGroups(string prefix) =>
        Assert.Throws<InvalidOperationException>(() => SnowIdSettings.Read(Layout(1, 6, 6, prefix)));

    [Fact]
    public void SqlSugarAndApplicationShareOneConcurrentSequence()
    {
        using var host = new Host();
        var settings = host.Services.GetRequiredService<SnowIdSettings>();
        Assert.Equal(new SnowIdSettings(1, 6, 6, "snowid"), settings);
        var batches = new long[8][];
        Parallel.For(0, batches.Length, i =>
        {
            var ids = batches[i] = new long[2000];
            for (var j = 0; j < ids.Length; j++)
            {
                var next = j % 2 == 0 ? YitIdHelper.NextId() : SqlSugar.StaticConfig.CustomSnowFlakeFunc();
                Assert.Equal(1L, (next >> 6) & 63);
                if (j > 0) Assert.True(next > ids[j - 1]);
                ids[j] = next;
            }
        });
        Assert.Equal(16000, batches.SelectMany(ids => ids).Distinct().Count());
    }

    [Fact]
    public async Task OnlyOneContenderImmediatelyTakesOverAnExitedLocalWorker()
    {
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") is not { } port) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:" + port);
        var db = redis.GetDatabase();
        var (locks, key) = WorkerLock(redis);
        // 输入流保持打开，直到取得真实子进程的启动时间。关闭后等它退出再写入残留租约。
        using var child = Process.Start(new ProcessStartInfo(OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh")
        {
            Arguments = OperatingSystem.IsWindows() ? "/d /q" : "",
            RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
        })!;
        string stale;
        try
        {
            stale = Fingerprint(Environment.MachineName.ToLowerInvariant(), child.Id, child.StartTime.ToUniversalTime().Ticks);
        }
        finally
        {
            child.StandardInput.Close();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        await db.StringSetAsync(key, stale, TimeSpan.FromSeconds(60));
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var contenders = Enumerable.Range(0, 8).Select(async _ =>
        {
            await start.Task;
            return locks.TryAcquireWorker("snowid", 1);
        }).ToArray();
        start.SetResult();
        try
        {
            var leases = await Task.WhenAll(contenders).WaitAsync(TimeSpan.FromSeconds(10));
            using var winner = Assert.Single(leases.OfType<ILockLease>());
            var current = await db.StringGetAsync(key);
            Assert.True(current.HasValue && current != stale);
            Assert.True(await db.KeyTimeToLiveAsync(key) is { TotalSeconds: > 45 and <= 60 });
        }
        finally
        {
            await db.KeyDeleteAsync(key);
        }
    }

    private static (RedisDistributedLock Locks, string Key) WorkerLock(IConnectionMultiplexer redis, TimeProvider? clock = null)
    {
        var ns = "luxiu:isolated:" + Guid.NewGuid().ToString("N");
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Redis:Namespace"] = ns }).Build();
        return (new RedisDistributedLock(redis, config, NullLogger<RedisDistributedLock>.Instance, clock ?? TimeProvider.System), ns + ":snowid:worker:1");
    }

    // 同步触发真实续租回调，异常由测试捕获，不在计时器线程上中止测试宿主。
    private sealed class RenewalClock : TimeProvider
    {
        public Action Tick { get; private set; } = null!;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Tick = () => callback(state);
            return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private class RedisStub : DispatchProxy
    {
        private Func<string, object?[], object> handle = null!;

        public static T For<T>(Func<string, object?[], object> handler) where T : class
        {
            var proxy = Create<T, RedisStub>();
            ((RedisStub)(object)proxy).handle = handler;
            return proxy;
        }

        protected override object Invoke(MethodInfo? method, object?[]? args) => handle(method!.Name, args!);
    }

    [Theory]
    [InlineData("timeout", true, 2)]
    [InlineData("redis-timeout", true, 2)]
    [InlineData("persistent", false, 2)]
    [InlineData("replaced", false, 2)]
    [InlineData("redis-error", false, 1)]
    public void RedisLeaseRenewalChecksOwnershipAfterTimeout(string failure, bool retained, int attempts)
    {
        var clock = new RenewalClock();
        var calls = 0;
        var db = RedisStub.For<IDatabase>((method, args) =>
        {
            if (method == nameof(IDatabase.Execute)) return RedisResult.Create((RedisValue)"OK");
            Assert.Equal(nameof(IDatabase.ScriptEvaluate), method);
            if (((RedisValue[])args[2]!).Length == 1)
            {
                if (failure == "persistent") throw new TimeoutException();
                return RedisResult.Create((RedisValue)1);
            }
            calls++;
            if (failure == "redis-error") throw new RedisException("unavailable");
            if (failure == "persistent" || calls == 1)
                throw failure == "timeout" ? new TimeoutException() :
                    new RedisTimeoutException(CommandFlags.None, "timeout", CommandStatus.Unknown);
            return RedisResult.Create((RedisValue)(failure == "replaced" ? 0 : 1));
        });
        var redis = RedisStub.For<IConnectionMultiplexer>((method, _) =>
        {
            Assert.Equal(nameof(IConnectionMultiplexer.GetDatabase), method);
            return db;
        });
        using var lease = WorkerLock(redis, clock).Locks.TryAcquireWorker("snowid", 1);
        Assert.NotNull(lease);
        clock.Tick();
        Assert.Equal(attempts, calls);
        Assert.Equal(!retained, lease.Lost.IsCancellationRequested);
        clock.Tick();
        Assert.Equal(retained ? attempts + 1 : attempts, calls);
    }

    private static string Fingerprint(string machine, int pid, long ticks) =>
        FormattableString.Invariant($"{Guid.NewGuid():N}|{machine}|{pid}|{ticks}");

    [Fact]
    public async Task OnlyConfirmedLocalPidReuseAllowsWorkerTakeover()
    {
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") is not { } port) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:" + port);
        var db = redis.GetDatabase();
        var (locks, key) = WorkerLock(redis);
        using var process = Process.GetCurrentProcess();
        var ticks = process.StartTime.ToUniversalTime().Ticks;
        var machine = Environment.MachineName;
        try
        {
            foreach (var owner in new[]
            {
                Fingerprint(machine, process.Id, ticks),
                Fingerprint(machine + "-other", process.Id, ticks - 1),
                Guid.NewGuid().ToString("N"),
                Fingerprint(machine, process.Id, 0),
                Fingerprint(machine, -1, ticks)
            })
            {
                await db.StringSetAsync(key, owner, TimeSpan.FromSeconds(60));
                using var rejected = locks.TryAcquireWorker("snowid", 1);
                Assert.Null(rejected);
                Assert.True(await db.StringGetAsync(key) == owner);
            }
            await db.StringSetAsync(key, Fingerprint(machine, process.Id, ticks - 1), TimeSpan.FromSeconds(60));
            using (var lease = locks.TryAcquireWorker("snowid", 1))
            {
                Assert.NotNull(lease);
                // 即使令牌相同，指纹不同也不允许旧持有者释放。
                var full = (await db.StringGetAsync(key)).ToString();
                await db.StringSetAsync(key, full + "-changed", TimeSpan.FromSeconds(60));
            }
            Assert.True(await db.KeyExistsAsync(key));
        }
        finally
        {
            await db.KeyDeleteAsync(key);
        }
    }

    [Fact]
    public async Task WorkerLeaseRejectsConflictRenewsAndAllowsTakeoverAfterShutdown()
    {
        using var host = new Host();
        using var first = host.WithWebHostBuilder(_ => { });
        var services = first.Services;
        using var competitor = host.WithWebHostBuilder(_ => { });
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") == null)
        {
            var generator = YitIdHelper.IdGenInstance;
            Assert.NotNull(competitor.Services);
            Assert.Same(generator, YitIdHelper.IdGenInstance);
            return;
        }

        using var monitor = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:" + Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT"));
        var db = monitor.GetDatabase();
        var key = host.RedisNamespace + ":snowid:worker:1";
        var owner = await db.StringGetAsync(key);
        Assert.True(owner.HasValue);
        using var process = Process.GetCurrentProcess();
        Assert.EndsWith(FormattableString.Invariant($"|{Environment.MachineName}|{process.Id}|{process.StartTime.ToUniversalTime().Ticks}"), owner.ToString());
        var error = Assert.Throws<InvalidOperationException>(() => competitor.Services);
        Assert.Contains("SnowId:WorkerId 1 is already leased", error.Message);
        Assert.True(owner == await db.StringGetAsync(key));
        Assert.True(await db.KeyExpireAsync(key, TimeSpan.FromSeconds(40)));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        while (await db.KeyTimeToLiveAsync(key) is not { TotalSeconds: > 45 })
            await Task.Delay(250, timeout.Token);
        Assert.True(owner == await db.StringGetAsync(key));
        await first.DisposeAsync();
        Assert.False(await db.KeyExistsAsync(key));

        using var replacement = host.WithWebHostBuilder(_ => { });
        var lifetime = replacement.Services.GetRequiredService<IHostApplicationLifetime>();
        var next = await db.StringGetAsync(key);
        Assert.True(next.HasValue && next != owner);
        // 模拟原租约失效后被新节点接管。旧宿主应停机且不得续期或删除新持有者的键。
        const string other = "replacement-owner";
        await db.StringSetAsync(key, other, TimeSpan.FromSeconds(60));
        var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStopping.Register(() => stopping.TrySetResult());
        await stopping.Task.WaitAsync(TimeSpan.FromSeconds(35));
        await replacement.DisposeAsync();
        Assert.True(await db.StringGetAsync(key) == other);
    }
}
