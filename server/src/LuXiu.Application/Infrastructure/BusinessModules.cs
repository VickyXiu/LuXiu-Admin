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
        services.AddScoped<InboxService>();
        services.AddScoped<IExpiryQueue>(sp => sp.GetRequiredService<InboxService>());
        services.AddScoped<ILockNotification>(sp => sp.GetRequiredService<InboxService>());
        services.AddScoped<IFileReference, NoticeFileReferenceService>();
        services.AddScoped<IFileReference, OaEvidenceService>();
        services.AddScoped<IDictionaryReferences, NoticeDictionaryReferenceService>();
        services.AddScoped<INoticeSchedule>(sp => sp.GetRequiredService<NoticePublishJob>());
        services.AddScoped<NoticeService>();
        services.AddScoped<IOrganizationLink, NoticeOrganizationLinkService>();
        services.AddScoped<ReportService>();
        services.AddScoped<IMenuReports>(sp => sp.GetRequiredService<ReportService>());
        services.AddScoped<PrintTemplateService>();
        services.AddScoped<WorkbenchService>();
        services.AddOaWorkflows();
        services.AddScoped<OaCandidateService>();
        services.AddScoped<OaDefinitionService>();
        services.AddScoped<OaWebhookService>();
        services.AddScoped<IApprovalSchedule, OaSlaJob>();
        services.SubscribeDelivery<OaDeliveryRequested, OaDeliveryHandler>();
        // 重试边界在一次签名和一次投递历史之外，每次重试重新签名。底层 HTTP 不重放 POST。
        services.AddHttpClient(OaDeliveryHandler.ClientName, http => http.Timeout = TimeSpan.FromSeconds(10))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(PublicHttp.Handler)
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        // 投递的重试与幂等由业务队列负责，HTTP 管道不得重放 POST。
        services.AddHttpClient(WebhookChannelService.ClientName).RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseCookies = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<OaReadService>();
        services.AddScoped<OaProcessService>();
        services.AddScoped<OaDelegateService>();
        services.AddScoped<IDictionaryReferences, OaDictionaryReferenceService>();
        services.AddScoped<NoticePublishJob>();
        services.AddScoped<NotificationService>();
        services.AddScoped<NotificationRuleService>();
        services.AddScoped<NotificationTemplateService>();
        services.AddScoped<INotificationChannelSender, InboxChannelService>();
        services.AddScoped<INotificationChannelSender, SmtpEmailChannelService>();
        services.AddScoped<IAccountMail, SmtpEmailChannelService>();
        services.AddScoped<INotificationChannelSender, WebhookChannelService>();
        services.AddScoped<NotificationChannelService>();
        services.AddScoped<NotificationDeliveryJob>();
    }
}
