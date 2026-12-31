using Quartz;

namespace LuXiu.Core;

/// <summary>按内置业务编码解析执行器，手动任务与计划任务共用同一注册表。</summary>
public static class TaskActionService
{
    internal delegate string Run(DateTime now, CancellationToken stop);

    /// <summary>宿主管理 Quartz 生命周期，作业及其数据库依赖在执行时按作用域解析。</summary>
    public static void AddTaskScheduling(this IServiceCollection services)
    {
        services.AddQuartz(q =>
        {
            // 一个测试进程和同机不同宿主都可能同时运行多个独立的调度器。
            var instanceName = $"LuXiu-{Guid.NewGuid():N}";
            q.UseInMemoryStore(store => store.MisfireThreshold = TimeSpan.FromSeconds(1));
            q.UseDefaultThreadPool(pool => pool.MaxConcurrency = 32);
            q.ConfigureScheduler(options =>
            {
                options.InstanceName = instanceName;
                options.ShutdownJobInterruption = ShutdownJobInterruption.WhenWaitingForJobs;
            });
        });
        services.AddQuartzHostedService(o =>
        {
            o.AwaitApplicationStarted = false;
            o.WaitForJobsToComplete = true;
        });
        services.AddSingleton<TaskRegistryService>();
        services.AddHostedService<TaskPlanHostedService>();
        services.AddScoped<OpenKeyExpiryJob>();
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Purge, (sp, _) => (now, stop) =>
        {
            var store = sp.GetRequiredService<Database>().Context;
            sp.GetRequiredService<LocalFileService>().Purge(store.Owner, now);
            sp.GetRequiredService<FileService>().PurgeDue(store, now, stop);
            return "OK";
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Expiry, (sp, _) => (_, stop) =>
        {
            sp.GetRequiredService<ExpiryReminderService>().Run(stop);
            var store = sp.GetRequiredService<Database>().Context;
            return JsonSerializer.Serialize(sp.GetRequiredService<TenantExpiryService>().Summary(store), JsonSerializerOptions.Web);
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Replay, (sp, _) => (_, stop) =>
        {
            sp.GetRequiredService<IHostJobs>().Replay(stop);
            return "OK";
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Mail, (sp, _) => (_, stop) =>
        {
            sp.GetRequiredService<IHostJobs>().Deliver(stop).GetAwaiter().GetResult();
            return "OK";
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Presence, (sp, _) => (_, _) =>
        {
            sp.GetRequiredService<OperationsService>().Heartbeat();
            return "OK";
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Revoke, (sp, _) => (now, stop) =>
        {
            sp.GetRequiredService<OpenKeyExpiryJob>().Run(now, stop);
            return "OK";
        });
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Approval, (sp, _) => (_, stop) =>
            Check(sp.GetRequiredService<IApprovalSchedule>().Run(stop)));
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Notices, (sp, _) => (_, stop) =>
            Check(sp.GetRequiredService<INoticeSchedule>().Run(stop)));
        services.AddKeyedScoped<Run>(ScheduledTaskSeed.Archive, (sp, _) => (_, stop) =>
            JsonSerializer.Serialize(sp.GetRequiredService<LogArchiveService>().Run(stop), JsonSerializerOptions.Web));
    }

    private static string Check(int errors) => errors > 0 ? throw new Fault(ErrorCodes.InternalError) : "OK";
}
