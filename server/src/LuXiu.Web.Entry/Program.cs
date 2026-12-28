var builder = WebApplication.CreateBuilder(args);
HostConfiguration.ValidateEnvironmentTargets(builder.Configuration, builder.Environment.EnvironmentName);
if (HostConfiguration.ListenUrl(builder.Configuration, builder.Environment.EnvironmentName) is { } url) builder.WebHost.UseUrls(url);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize =
    HostConfiguration.Bytes(builder.Configuration, "Multipart:MaxRequestSize"));
builder.AddStructuredLogging();
builder.AddInfrastructure();
builder.Services.AddApplicationServices();
builder.Services.AddWebApi(builder.Configuration);

await using var app = builder.Build();
app.WarnAboutOverrides();
// 迁移账本和种子也要发号，在访问数据库之前先抢占并持续续租。
app.Services.GetRequiredService<SnowIdLease>().Acquire();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<Bootstrap>().Initialize();
if (app.Configuration.Switch("Database:Initialization:PreviewOnly") ||
    app.Configuration.Switch("Database:Initialization:ExitAfterInitialization"))
    return;
app.UseMiddleware<Errors>();
app.UseSwagger();
app.UseSwaggerUI();
app.UseRouting();
app.UseCors();
app.UseMiddleware<SignatureGateway>();
app.UseAuthentication();
app.UseAuthorization();
app.MapHub<RealtimeHub>("/hubs/realtime", options => options.CloseOnAuthenticationExpiration = true);
app.MapControllers();
await app.StartAsync();
await app.WaitForShutdownAsync();

/// <summary>后端应用入口与集成测试宿主。</summary>
public partial class Program;
