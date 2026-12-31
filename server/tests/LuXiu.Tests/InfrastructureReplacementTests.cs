using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Backplane;

public partial class ApiTests
{
    private sealed class FailedProbe : IHealthCheck
    {
        public int Calls;
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            await Task.Yield();
            return HealthCheckResult.Degraded("private-diagnostic");
        }
    }

    [Fact]
    public async Task ConcurrentHealthProbesShareOneLocalReportWithoutExposingDiagnostics()
    {
        var failed = new FailedProbe();
        using var isolated = new Host
        {
            TestServices = services => services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                options.Registrations.Remove(options.Registrations.Single(c => c.Name == "redis"));
                options.Registrations.Add(new HealthCheckRegistration("redis", failed, HealthStatus.Degraded, null));
            })
        };
        using var node = isolated.WithWebHostBuilder(b => b.UseSetting("Operations:Health:ResultCacheMs", "30000"));
        using var client = node.CreateClient();
        var checks = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.GetStringAsync("/health")));
        var json = Assert.Single(checks.Distinct());
        Assert.DoesNotContain("private-diagnostic", json);
        var report = JsonNode.Parse(json)!;
        Assert.Equal("Degraded", report["status"]!.ToString());
        Assert.True(report["database"]!.GetValue<bool>());
        Assert.False(report["redis"]!.GetValue<bool>());
        using var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.True(JsonNode.DeepEquals(report, await ready.Content.ReadFromJsonAsync<JsonNode>()));
        Assert.Equal("Alive", (await client.GetFromJsonAsync<JsonNode>("/health/live"))!["status"]!.ToString());
        Assert.Equal(1, failed.Calls);
    }

    private sealed class UnavailableWebhook : HttpMessageHandler
    {
        public int Calls;
        public HttpMethod? Method;
        public Uri? Target;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            Method = request.Method;
            Target = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }

    [Fact]
    public async Task WebhookFactoryEnforcesOriginsAndNeverRetriesAnUnsafePost()
    {
        var transport = new UnavailableWebhook();
        using var isolated = new Host
        {
            TestServices = services => services.AddHttpClient(WebhookChannelService.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => transport)
        };
        var probe = new ApiTests(isolated);
        using var http = probe.api;
        await probe.Login();
        const string kind = "SYSTEM_ALERT";
        const string path = "notification-rules/" + kind;
        const string origin = "https://hooks.example.invalid";
        var rule = await Rule(probe, kind);
        rule["webhookEnabled"] = true;
        rule["webhookUrl"] = origin + "/alert";
        await probe.Call(path, rule, method: "PUT");

        async Task CheckDelivery()
        {
            var result = await probe.Call(path + "/test", method: "POST");
            var hook = Assert.Single(result["results"]!.AsArray(), i => i!["channel"]!.ToString() == "WEBHOOK");
            Assert.Equal("ATTENTION", hook!["status"]!.ToString());
            Assert.DoesNotContain(origin, result.ToString());
        }

        await CheckDelivery();
        Assert.Equal(0, transport.Calls);
        Host.SetParameter(isolated.Services, "notification.allowed_webhook_origins", origin);
        await CheckDelivery();
        Assert.Equal(HttpMethod.Post, transport.Method);
        Assert.Equal(new Uri(origin + "/alert"), transport.Target);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task CachedCatalogPreservesTenantOverridesAndRefreshesBothRevisionLevels()
    {
        using var isolated = new Host();
        var company = new ApiTests(isolated);
        using var http = company.api;
        await company.NewOwner(2);
        using var node = Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") != null
            ? isolated.WithWebHostBuilder(b => b.UseSetting("SnowId:WorkerPrefix", "revision-peer")) : null;
        using var other = (node ?? isolated).CreateClient();
        other.DefaultRequestHeaders.Authorization = http.DefaultRequestHeaders.Authorization;
        const string route = "dicts/all?codes=org_type";
        static JsonNode Department(JsonNode data) =>
            data["org_type"]!.AsArray().Single(x => x!["value"]!.ToString() == "301")!;
        async Task<JsonNode> OtherRead() =>
            Department((await other.GetFromJsonAsync<JsonNode>("/api/v1/" + route))!["data"]!);

        var item = Department(await company.Call(route));
        CheckOverride(await OtherRead(), false);
        item["ownerScope"] = "TENANT";
        item["label"] = "设计部门";
        await company.Call("dict-items/" + Id(item), item, method: "PUT");
        CheckOverride(Department(await company.Call(route)), true);
        var cached = await OtherRead();
        Assert.Equal("设计部门", cached["label"]!.ToString());
        Assert.Equal("TENANT", cached["source"]!.ToString());
        CheckOverride(cached, true);
        await company.Call("dict-items/" + Id(item) + "/reset", method: "POST");
        CheckOverride(await OtherRead(), false);

        static async Task<string> Brand(HttpClient client) =>
            (await client.GetFromJsonAsync<JsonNode>("/api/v1/auth/me"))!["data"]!["siteTitle"]!.ToString();
        Assert.Equal(await Brand(http), await Brand(other));
        Host.SetParameter(isolated.Services, ParameterSeed.SiteTitle, "公共发布中心");
        Assert.Equal("公共发布中心", await Brand(other));
        await company.EditSetting(ParameterSeed.SiteTitle, "研发中心");
        Assert.Equal("研发中心", await Brand(http));
        Assert.Equal("研发中心", await Brand(other));
    }

    [Fact]
    public async Task FusionCacheSharesValuesAndInvalidatesPeersWithTheRedisBackplane()
    {
        using var isolated = new Host { UseDefaultCaptcha = true };
        Host.SetParameter(isolated.Services, "captcha.issue_limit", "1");
        using var peer = isolated.WithWebHostBuilder(b => b.UseSetting("SnowId:WorkerPrefix", "cache-peer"));
        var first = isolated.Services.GetRequiredService<BusinessCache>();
        var second = peer.Services.GetRequiredService<BusinessCache>();
        var fusion = peer.Services.GetRequiredService<IFusionCache>();
        var shared = Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") != null;
        Assert.Equal(shared, fusion.HasDistributedCache);
        Assert.Equal(shared, fusion.HasBackplane);
        const string group = "dict:peer:";
        var key = first.Key(Store.System, group + Guid.NewGuid().ToString("N"));
        Assert.Equal("first", first.Read(key, 60, () => "first"));
        Assert.Equal(shared ? "first" : "second", second.Read(key, 60, () => "second"));
        Assert.Contains(key, second.Local(Store.System, group));
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fusion.Events.Memory.Remove += (_, e) =>
        {
            if (e.Key == key) removed.TrySetResult();
        };
        fusion.Events.Backplane.MessageReceived += (_, e) =>
        {
            if (e.Message.CacheKey == key && e.Message.Action == BackplaneMessageAction.EntryRemove)
                received.TrySetResult();
        };
        first.Remove(key);
        if (shared)
            await Task.WhenAll(received.Task, removed.Task).WaitAsync(TimeSpan.FromSeconds(10));
        else
        {
            Assert.Equal("second", second.Read(key, 60, () => "unexpected"));
            second.Remove(key);
        }
        Assert.Equal("fresh", second.Read(key, 60, () => "fresh"));
        second.Remove(key);
        Assert.DoesNotContain(key, second.Local(Store.System, group));

        using var client = isolated.CreateClient();
        using var other = peer.CreateClient();
        const string path = "/api/v1/auth/captcha";
        using var issued = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        using var next = await other.GetAsync(path);
        Assert.Equal(shared ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK, next.StatusCode);
        if (shared) Assert.True(next.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }
}
