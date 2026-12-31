using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Quartz.Impl.Matchers;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData("DEFAULT", MisfireInstruction.SmartPolicy, MisfireInstruction.SmartPolicy)]
    [InlineData("FIRE_ONCE", MisfireInstruction.CronTrigger.FireOnceNow, MisfireInstruction.SimpleTrigger.RescheduleNowWithExistingRepeatCount)]
    [InlineData("IGNORE", MisfireInstruction.CronTrigger.DoNothing, MisfireInstruction.SimpleTrigger.RescheduleNextWithExistingCount)]
    [InlineData("SKIP", MisfireInstruction.CronTrigger.DoNothing, MisfireInstruction.SimpleTrigger.RescheduleNextWithExistingCount)]
    public void QuartzAppliesBothScheduleKindsAndTheirMisfirePolicies(string policy, int cron, int interval)
    {
        var day = new DateTime(2026, 12, 27, 1, 0, 0, DateTimeKind.Utc); // 周日
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        var key = new JobKey("job", "scope");
        var row = new ScheduledTask { CronExpression = "0 0 9 * * 0", MisfirePolicy = policy };
        var weekly = Assert.IsAssignableFrom<ICronTrigger>(TaskSchedule.Trigger(row, zone, key, day));
        Assert.Equal(cron, weekly.MisfireInstruction);
        Assert.Equal(zone, weekly.TimeZone);
        Assert.Equal(day.AddDays(7), weekly.GetFireTimeAfter(day)?.UtcDateTime);
        Assert.Equal(day.AddDays(7), TaskSchedule.Next("0 0 9 * * 7", day, zone));
        Assert.Equal(day.AddDays(1), TaskSchedule.Next("0 0 9 * * 1-5", day, zone));
        Assert.Equal(day.AddDays(1), TaskSchedule.Next("0 0 9 * * 0-7", day, zone));
        Assert.Equal(day.AddDays(1), TaskSchedule.Next("0 0 9 * * 1-7", day, zone));
        Assert.Equal(day.AddDays(2), TaskSchedule.Next("0 0 9 * * 0-7/2", day, zone));
        row.CronExpression = "3500ms";
        var simple = Assert.IsAssignableFrom<ISimpleTrigger>(TaskSchedule.Trigger(row, zone, key, day));
        Assert.Equal(interval, simple.MisfireInstruction);
        Assert.Equal(TimeSpan.FromMilliseconds(3500), simple.RepeatInterval);
    }

    [Fact]
    public void QuartzKeepsFractionalIntervalsWithoutRepeatingAnAlreadyCompletedSlot()
    {
        using var isolated = new Host();
        using var scope = isolated.Services.CreateScope();
        var services = scope.ServiceProvider;
        var main = services.GetRequiredService<Database>().Main;
        var start = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60);
        var task = main.Rows<ScheduledTask>().Single(t => t.Code == ScheduledTaskSeed.Notices);
        task.CronExpression = "2500ms";
        task.NextRunAt = start.UtcDateTime;
        main.Save(task, task.Version);
        for (var index = 0; index < 4; index++)
        {
            var at = start.AddMilliseconds(index * 2500);
            var next = at.AddMilliseconds(2500).UtcDateTime;
            var operations = ActivatorUtilities.CreateInstance<OperationsService>(services, new Future(at));
            operations.Fire(task.Id, task.Id, task.Version, next, default);
            operations.Fire(task.Id, task.Id, task.Version, next, default);
            Assert.Equal(index + 1, main.Rows<ScheduledTaskLog>().Count(x => x.TaskId == task.Id && x.Status == "SUCCESS"));
        }
    }

    // 不运行无关系统任务。第一次执行留到企业开户和暂停操作完成后再由真实 HTTP 改期触发。
    private sealed class OnlyNotices : IModuleSeed
    {
        public void Apply(Store main)
        {
            foreach (var task in main.Rows<ScheduledTask>().ToList())
            {
                task.Status = task.Code == ScheduledTaskSeed.Notices ? 1 : 2;
                task.CronExpression = "3600000ms";
                task.NextRunAt = task.Status == 1 ? DateTime.UtcNow.AddHours(1) : null;
                main.Save(task, task.Version);
            }
        }
    }

    [Fact]
    public async Task QuartzAutomaticallyAppliesCommittedSchedulesAndShutsDownCleanly()
    {
        IScheduler scheduler;
        using (var isolated = new Host
        {
            AutomaticTasks = true,
            TestServices = services => services.AddSingleton<IModuleSeed>(new OnlyNotices())
        })
        {
            var system = new ApiTests(isolated);
            using var http = system.api;
            using var scope = isolated.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            scheduler = await isolated.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            Assert.True(scheduler.IsStarted);
            var task = db.Main.Rows<ScheduledTask>().Single(x => x.Code == ScheduledTaskSeed.Notices);
            JobKey Key(Store store) => new(task.Code, "scheduled:" + store.Owner);
            Assert.Equal(Key(db.Main), Assert.Single(await scheduler.GetJobKeys(GroupMatcher<JobKey>.AnyGroup())));
            await system.Login();
            var (shared, a) = await OpenCompany(isolated, system, db, 1);
            var (dedicated, b) = await OpenCompany(isolated, system, db, 2);
            using var sharedApi = shared.api;
            using var dedicatedApi = dedicated.api;
            foreach (var tenant in new[] { a, b })
            {
                Assert.True(await scheduler.CheckExists(Key(tenant)));
                Assert.Empty(tenant.Rows<ScheduledTask>().ToList());
            }

            Assert.Throws<InvalidOperationException>(() => db.Main.Atomic<bool>(() =>
            {
                var changed = db.Main.Get<ScheduledTask>(task.Id);
                changed.Status = 2;
                db.Main.Save(changed, changed.Version);
                throw new InvalidOperationException("rollback");
            }));
            Assert.True(await scheduler.CheckExists(Key(db.Main)));
            var path = $"ops/tasks/{task.Id}";
            var paused = await shared.Call(path + "/status", new { status = 2, version = task.Version }, method: "PUT");
            Assert.False(await scheduler.CheckExists(Key(a)));
            await system.Call(path + "/schedule", new { intervalMs = 2500, misfirePolicy = "FIRE_ONCE", version = task.Version }, method: "PUT");
            var active = Assert.IsAssignableFrom<ISimpleTrigger>(Assert.Single(await scheduler.GetTriggersOfJob(Key(b))));
            Assert.Equal(TimeSpan.FromMilliseconds(2500), active.RepeatInterval);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            async Task WaitForRun(Store store)
            {
                while (!store.Rows<ScheduledTaskLog>().Any(x => x.TaskId == task.Id && x.TriggerType == "SCHEDULED" && x.Status == "SUCCESS"))
                    await Task.Delay(100, timeout.Token);
            }
            await WaitForRun(db.Main);
            await WaitForRun(b);
            Assert.Empty(a.Rows<ScheduledTaskLog>().ToList());
            await shared.Call(path + "/trigger", method: "POST");
            Assert.Equal("MANUAL", Assert.Single(a.Rows<ScheduledTaskLog>().ToList()).TriggerType);
            await shared.Call(path + "/status", new { status = 1, version = Rev(paused) }, method: "PUT");
            Assert.True(await scheduler.CheckExists(Key(a)));
            await shared.Call(path + "/reset", method: "POST");
            await WaitForRun(a);
            Assert.Empty(a.Rows<ScheduledTask>().ToList());
            Assert.Empty(b.Rows<ScheduledTask>().ToList());
        }
        Assert.True(scheduler.IsShutdown);
    }
}
