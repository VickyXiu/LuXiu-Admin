using Microsoft.Extensions.Http.Resilience;
using System.Reflection;
namespace LuXiu.Application;

/// <summary>注册业务服务、扩展点及反射发现的实体和种子。</summary>
public static class BusinessModules
{
    /// <summary>连接协作办理、报表打印与核心模块。</summary>
    public static void AddBusinessModules(this IServiceCollection services)
    {
        services.AddSingleton<ISchemaPlan, EntitySchemaPlan>();
        // ISqlSugarEntitySeedData<T> 继承 IModuleSeed，单表与多表种子只注册一次。
        var seeds = EntitySchemaPlan.Assemblies.SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false } && typeof(IModuleSeed).IsAssignableFrom(t))
            .OrderBy(t => t.GetCustomAttribute<SeedOrderAttribute>()?.Order ?? int.MaxValue)
            .ThenBy(t => t.FullName, StringComparer.Ordinal);
        foreach (var seed in seeds)
        {
            services.AddScoped(seed);
            services.AddScoped(typeof(IModuleSeed), sp => sp.GetRequiredService(seed));
            foreach (var source in seed.GetInterfaces().Where(i => i.IsGenericType &&
                         i.GetGenericTypeDefinition() == typeof(ISqlSugarEntitySeedData<>)))
                services.AddScoped(source, sp => sp.GetRequiredService(seed));
        }

        services.Subscribe<NoticeDistribution, NoticeDistributionHandler>();
        services.AddScoped<Inbox>();
        services.AddScoped<IExpiryQueue>(sp => sp.GetRequiredService<Inbox>());
        services.AddScoped<ILockNotification>(sp => sp.GetRequiredService<Inbox>());
        services.AddScoped<IFileReference, NoticeFiles>();
        services.AddScoped<IFileReference, OaEvidence>();
        services.AddScoped<IDictionaryReferences, NoticeReferences>();
        services.AddScoped<INoticeSchedule>(sp => sp.GetRequiredService<NoticeScheduler>());
        services.AddScoped<Notices>();
        services.AddScoped<IOrganizationLink, NoticeOrganizationLink>();
        services.AddScoped<Reports>();
        services.AddScoped<IMenuReports>(sp => sp.GetRequiredService<Reports>());
        services.AddScoped<Templates>();
        services.AddScoped<Workbench>();
        services.AddOaWorkflows();
        services.AddScoped<OaCandidates>();
        services.AddScoped<OaDefinitions>();
        services.AddScoped<OaHooks>();
        services.AddScoped<IApprovalSchedule, OaSchedule>();
        services.SubscribeDelivery<OaDeliveryRequested, OaDispatcher>();
        // 重试边界在一次签名和一次投递历史之外，每次重试重新签名。底层 HTTP 不重放 POST。
        services.AddHttpClient(OaDispatcher.ClientName, http => http.Timeout = TimeSpan.FromSeconds(10))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(PublicHttp.Handler)
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        // 投递的重试与幂等由业务队列负责，HTTP 管道不得重放 POST。
        services.AddHttpClient(WebhookChannelSender.ClientName).RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseCookies = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<OaReader>();
        services.AddScoped<OaProcesses>();
        services.AddScoped<OaDelegates>();
        services.AddScoped<IDictionaryReferences, OaReferences>();
        services.AddScoped<NoticeScheduler>();
        services.AddScoped<Notifications>();
        services.AddScoped<NotificationRules>();
        services.AddScoped<NotificationTemplateService>();
        services.AddScoped<INotificationChannelSender, InboxChannelSender>();
        services.AddScoped<INotificationChannelSender, SmtpEmailChannelSender>();
        services.AddScoped<IAccountMail, SmtpEmailChannelSender>();
        services.AddScoped<INotificationChannelSender, WebhookChannelSender>();
        services.AddScoped<ChannelRouter>();
        services.AddScoped<NotificationDispatcher>();
    }
}
