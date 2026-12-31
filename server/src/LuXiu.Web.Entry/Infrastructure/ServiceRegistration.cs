using Mapster;
using MapsterMapper;
using Microsoft.Extensions.Http.Resilience;

/// <summary>应用服务注册。</summary>
public static class ServiceRegistration
{
    /// <summary>注册各业务领域的应用服务。</summary>
    public static void AddApplicationServices(this IServiceCollection services)
    {
        // 每个宿主使用独立配置，在启动时校验两个业务程序集中的显式映射。
        var mappings = new TypeAdapterConfig { RequireExplicitMapping = true, RequireDestinationMemberSource = true };
        mappings.Scan(typeof(IWorkspace).Assembly, typeof(BusinessModules).Assembly);
        mappings.Compile();
        services.AddSingleton(mappings);
        services.AddScoped<IMapper, ServiceMapper>();

        services.AddBusinessModules();
        services.AddScoped<IErrorMessageLocalizer, LocalizedErrorService>();
        services.AddScoped<TranslationService>();
        services.AddScoped<SecretValueService>();
        services.AddScoped<RuntimeSettingService>();
        services.AddScoped<ParameterService>();
        services.AddScoped<ParameterManagementService>();
        services.AddSingleton<RegionSyncSchedulerService>();
        services.AddScoped<RegionSyncService>();
        services.AddScoped<RegionService>();
        services.AddHttpClient<AmapDistrictService>((sp, client) =>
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
        services.AddScoped<LocalFileService>();
        S3ObjectService.Register(services);
        services.AddScoped<StorageConfigService>();
        services.AddScoped<FileService>();
        services.AddSingleton<IImageProcessingService, ImageProcessingService>();
        services.AddScoped<FilePreviewService>();
        services.AddScoped<OrganizationImportService>();
        services.AddSingleton<ImportCacheService>();
        services.AddScoped<LanguageService>();
        services.AddScoped<ContentTranslationService>();
        services.AddScoped<Database>();
        services.AddScoped<TenantService>();
        services.AddScoped<SiteSettingService>();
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
        services.AddScoped<LoginEntryService>();
        services.AddScoped<AccountDirectoryService>();
        services.AddScoped<SignInService>();
        services.AddScoped<TotpService>();
        services.AddScoped<AccountDirectoryService>();
        services.AddScoped<AuthProviderService>();
        services.AddScoped<ExternalAuthService>();
        services.AddScoped<ILdapAuthenticator, LdapAuthenticatorService>();
        services.AddHttpClient<IOAuthProviderClient, OAuthProviderService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 262144;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(PublicHttp.Handler);
        services.AddHttpClient<OidcService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 262144;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(sp => PublicHttp.OidcHandler(sp.GetRequiredService<IConfiguration>()))
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<DictionaryService>();
        services.AddScoped<IDictionaryReferences, OrganizationDictionaryReferenceService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<RoleService>();
        services.AddScoped<UserService>();
        services.AddScoped<UserCredentialService>();
        services.AddScoped<AccountPreferenceService>();
        services.AddScoped<FormSchemaService>();
        services.AddScoped<AuditService>();
        services.AddScoped<OpenAppService>();
        services.AddScoped<OpenPolicyService>();
        services.AddScoped<OnlineUserService>();
        services.AddScoped<EmployeeSessionService>();
        services.AddScoped<OperationsService>();
        services.AddScoped<ScheduleSettingService>();
        services.AddScoped<DevtoolsService>();
        services.AddSingleton<HealthProbeService>();
        services.AddTaskScheduling();
        services.AddScoped<TenantExpiryService>();
        services.AddScoped<TenantFeatureService>();
        services.AddScoped<AccountLockService>();
        services.AddScoped<RoleMemberService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<ExpiryReminderService>();
        services.AddScoped<ReminderSettingService>();
        services.AddScoped<AccountLinkService>();
        services.AddHttpClient("challenge", c => c.Timeout = TimeSpan.FromSeconds(5))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods())
            .SelectPipelineByAuthority();
        services.AddScoped<ManagementListService>();
        services.AddScoped<MenuService>();
        services.AddScoped<LogArchiveService>();
        services.AddScoped<IInterfaceDocs, InterfaceDocs>();
        services.AddScoped<CacheGroupService>();
        services.AddMemoryCache();
    }
}
