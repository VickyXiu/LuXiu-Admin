using Microsoft.Extensions.Http.Resilience;

/// <summary>应用服务注册。</summary>
public static class ServiceRegistration
{
    /// <summary>注册各业务领域的应用服务。</summary>
    public static void AddApplicationServices(this IServiceCollection services)
    {
        services.AddBusinessModules();
        services.AddScoped<IErrorMessageLocalizer, LocalizedErrors>();
        services.AddScoped<Translations>();
        services.AddScoped<SecretValues>();
        services.AddScoped<RuntimeSettings>();
        services.AddScoped<Parameters>();
        services.AddScoped<ParameterManagement>();
        services.AddSingleton<RegionSyncWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<RegionSyncWorker>());
        services.AddScoped<RegionSync>();
        services.AddScoped<RegionDirectory>();
        services.AddHttpClient<AmapDistrictClient>((sp, client) =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var uri = new Uri(cfg.RequiredText("Amap:BaseUrl"), UriKind.Absolute);
            if (uri.Scheme != Uri.UriSchemeHttps && !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp)
                || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" || uri.AbsolutePath != "/")
                throw new InvalidOperationException("Invalid Amap:BaseUrl");
            client.BaseAddress = uri;
            client.Timeout = TimeSpan.FromSeconds(cfg.Number("Amap:TimeoutSeconds", 1, 120));
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false, UseCookies = false
        });
        services.AddScoped<LocalFiles>();
        services.AddScoped<StorageConfigs>();
        services.AddScoped<TenantFiles>();
        services.AddScoped<FilePreviews>();
        services.AddScoped<OrganizationImports>();
        services.AddSingleton<ImportCache>();
        services.AddScoped<LanguageService>();
        services.AddScoped<ContentTranslations>();
        services.AddScoped<Database>();
        services.AddScoped<TenantService>();
        services.AddScoped<SiteSettings>();
        services.AddScoped<Access>();
        services.AddScoped<Bootstrap>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICaptchaRenderer, CaptchaRenderer>();
        services.AddScoped<Captchas>();
        services.AddHttpContextAccessor();
        services.AddSingleton<ClientMetadataParser>();
        services.AddScoped(sp => new Lazy<ClientMetadata>(() =>
        {
            var context = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
            return sp.GetRequiredService<ClientMetadataParser>().Parse(
                context?.Request.Headers.UserAgent.ToString(), context?.Connection.RemoteIpAddress);
        }));
        services.AddScoped<RefreshTickets>();
        services.AddScoped<AuthService>();
        services.AddScoped<LoginEntry>();
        services.AddScoped<AuthProviders>();
        services.AddScoped<ExternalAccounts>();
        services.AddScoped<ILdapAuthenticator, LdapAuthenticator>();
        services.AddHttpClient<IOAuthProviderClient, OAuthProviderClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 262144;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(PublicHttp.Handler);
        services.AddHttpClient<OidcClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 262144;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(sp => PublicHttp.OidcHandler(sp.GetRequiredService<IConfiguration>()))
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<DictionaryService>();
        services.AddScoped<IDictionaryReferences, OrganizationReferences>();
        services.AddScoped<Organizations>();
        services.AddScoped<Roles>();
        services.AddScoped<Users>();
        services.AddScoped<UserCredentials>();
        services.AddScoped<AccountPreferences>();
        services.AddScoped<FormSchemas>();
        services.AddScoped<Audits>();
        services.AddScoped<OpenApps>();
        services.AddScoped<OpenGovernance>();
        services.AddScoped<OnlineUsers>();
        services.AddScoped<EmployeeSessions>();
        services.AddScoped<Operations>();
        services.AddScoped<ScheduleSettings>();
        services.AddScoped<DevelopmentTools>();
        services.AddSingleton<HealthProbe>();
        services.AddHostedService<NoticeWorker>();
        services.AddHostedService<ApprovalDeliveryWorker>();
        services.AddScoped<TenantExpiry>();
        services.AddScoped<TenantFeatures>();
        services.AddScoped<AccountLocks>();
        services.AddScoped<RoleMembers>();
        services.AddScoped<Profiles>();
        services.AddScoped<ExpiryReminders>();
        services.AddScoped<ReminderPreferences>();
        services.AddScoped<AccountLinks>();
        services.AddHttpClient("challenge", c => c.Timeout = TimeSpan.FromSeconds(5))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<ManagementLists>();
        services.AddScoped<Menus>();
        services.AddScoped<LogArchives>();
        services.AddScoped<IInterfaceDocs, InterfaceDocs>();
        services.AddScoped<CacheGroups>();
        services.AddMemoryCache();
    }
}
