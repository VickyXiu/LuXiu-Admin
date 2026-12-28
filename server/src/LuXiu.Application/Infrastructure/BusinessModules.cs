namespace LuXiu.Application;

/// <summary>注册业务服务、平台扩展点和完整的数据库升级计划。</summary>
public static class BusinessModules
{
    /// <summary>连接协作办理、报表打印与核心模块。</summary>
    public static void AddBusinessModules(this IServiceCollection services)
    {
        services.AddSingleton<ISchemaPlan, ApplicationSchema>();
        services.AddSingleton<IModuleSeed, ReportDatasetSeed>();
        services.AddSingleton<IModuleSeed, NotificationSeed>();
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
        services.AddScoped<OaCandidates>();
        services.AddScoped<OaDefinitions>();
        services.AddScoped<OaHooks>();
        services.AddScoped<IApprovalSchedule, OaSchedule>();
        services.AddScoped<OaDispatcher>();
        services.AddHttpClient(OaDispatcher.ClientName, http => http.Timeout = TimeSpan.FromSeconds(10))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(PublicHttp.Handler);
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
