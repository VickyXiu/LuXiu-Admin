using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public void CancelledTaskRecordsFailureAndReleasesLease()
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var task = db.Main.Rows<ScheduledTask>().First(t => t.Code == ScheduledTaskSeed.Expiry);
        var ops = scope.ServiceProvider.GetRequiredService<Operations>();
        Assert.Throws<OperationCanceledException>(() => ops.Trigger(task.Id, new CancellationToken(true)));
        var query = new Query();
        query.ConfigureSize(1, 1);
        var log = Assert.Single(ops.Logs(task.Id, query).Items);
        Assert.Equal("FAILED", log.Status);
        Assert.Equal("SUCCESS", ops.Trigger(task.Id, default).LastStatus);
    }

    [Fact]
    public async Task CompetingNodesRecordOnlyOneRunAndLogSkippedAttempts()
    {
        await Login();
        var task = (await Call("ops/tasks?keyword=tenant_expiry"))["items"]![0]!;
        var path = "ops/tasks/" + Id(task);
        var key = "task:" + Store.Platform + ":" + task["code"];
        var locks = host.Services.GetRequiredService<IDistributedLock>();
        IDistributedLock competitor = locks is MemoryDistributedLock ? new MemoryDistributedLock()
            : ActivatorUtilities.CreateInstance<RedisDistributedLock>(host.Services);
        using (var lease = competitor.TryAcquire(key))
        {
            Assert.NotNull(lease);
            Assert.Null(locks.TryAcquire(key));
            var error = await Call(path + "/trigger", status: 409, method: "POST");
            Assert.Equal(ErrorCodes.TaskRunning, error["code"]!.ToString());
            var latest = (await Call(path + "/logs?pageSize=1"))["items"]![0]!;
            Assert.Equal("SKIPPED_LOCKED", latest["status"]!.ToString());
            Assert.Equal("MANUAL", latest["triggerType"]!.ToString());
        }
        await Call(path + "/trigger", method: "POST");
        var log = (await Call(path + "/logs?pageSize=1"))["items"]![0]!;
        Assert.Equal("SUCCESS", log["status"]!.ToString());
        Assert.Equal(Id(task), log["taskId"]!.ToString());
        Assert.True(log["durationMs"]!.GetValue<int>() >= 0);
        Assert.NotEmpty(log["traceId"]!.ToString());
        Assert.NotEmpty(log["nodeId"]!.ToString());
        await Call("ops/tasks/1/logs", status: 404);
        var tenantId = Id(await CreateTenant(1, host.Password));
        Token(await Call("auth/login", new { account = "owner", password = host.Password, tenantId }));
        await Call(path + "/logs", status: 404);
    }
}
