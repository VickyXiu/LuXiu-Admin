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
    public async Task OnlyOneContenderWinsAfterThePreviousWorkerExpires()
    {
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") is not { } port) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:" + port);
        var db = redis.GetDatabase();
        var (locks, key) = WorkerLock(redis);
        const string stale = "previous-holder";
        await db.StringSetAsync(key, stale, TimeSpan.FromMinutes(1));
        Assert.Null(locks.TryAcquireWorker("snowid", 1));
        Assert.Equal(stale, (string?)await db.StringGetAsync(key));
        Assert.True(await db.KeyExpireAsync(key, TimeSpan.Zero));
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

    private static (RedisDistributedLock Locks, string Key) WorkerLock(IConnectionMultiplexer redis)
    {
        var ns = "luxiu:isolated:" + Guid.NewGuid().ToString("N");
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Redis:Namespace"] = ns }).Build();
        return (new RedisDistributedLock(redis, config, NullLogger<RedisDistributedLock>.Instance), ns + ":snowid:worker:1");
    }

    [Fact]
    public async Task ReplacementOwnerSurvivesDisposalOfTheOriginalLease()
    {
        if (Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") is not { } port) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:" + port);
        var db = redis.GetDatabase();
        var (locks, key) = WorkerLock(redis);
        try
        {
            var original = Assert.IsAssignableFrom<ILockLease>(locks.TryAcquireWorker("snowid", 1));
            Assert.True(original.Lost.CanBeCanceled);
            const string other = "replacement-owner";
            await db.StringSetAsync(key, other, TimeSpan.FromSeconds(60));
            original.Dispose();
            original.Dispose();
            Assert.Equal(other, (string?)await db.StringGetAsync(key));
            Assert.Null(locks.TryAcquireWorker("snowid", 1));
        }
        finally { await db.KeyDeleteAsync(key); }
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
