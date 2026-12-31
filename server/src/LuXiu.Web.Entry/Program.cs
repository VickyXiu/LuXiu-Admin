using Scalar.AspNetCore;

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
// 在业务数据写入前占用发号节点，并在应用存活期间持续续租。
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
app.UseRateLimiter();
app.UseMiddleware<SignatureGateway>();
app.UseAuthentication();
app.UseAuthorization();
app.MapHub<RealtimeHub>("/hubs/realtime", options => options.CloseOnAuthenticationExpiration = true);
app.MapControllers();
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
    app.MapScalarApiReference(options => options
        .AddDocument("v1", "LuXiu", "/swagger/v1/swagger.json")
        .DisableAgent()
        .DisableTelemetry());
await app.StartAsync();
await app.WaitForShutdownAsync();

/// <summary>后端应用入口与集成测试宿主。</summary>
public partial class Program;
