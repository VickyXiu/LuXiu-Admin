using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public partial class ApiTests
{
    private static Database OaDatabase(IServiceScope scope, OaTeam team)
    {
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        db.SelectTenant(db.Main.Get<Tenant>(long.Parse(team.Tenant)));
        return db;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaSlaUsesTenantJobForFourActionsExactlyOnceAndRanksTimeouts(int kind)
    {
        var team = await OaSetup(kind);
        using var scope = host.Services.CreateScope();
        var db = OaDatabase(scope, team);
        var store = db.Context;
        var job = store.Effective<ScheduledTask>().Single(t => t.Code == ScheduledTaskSeed.Approval);
        var operations = scope.ServiceProvider.GetRequiredService<Operations>();
        var rows = new Dictionary<string, long>();
        foreach (string action in new[] { "REMIND", "ESCALATE", "AUTO_APPROVE", "AUTO_REJECT", "USER" })
        {
            object config = action switch
            {
                "ESCALATE" => new { action, hours = 1.5m, escalateTo = "MANAGER" },
                "USER" => new { action = "ESCALATE", hours = 1.5m, escalateTo = "USER", targetUserId = team.C },
                _ => new { action, hours = 1.5m }
            };
            var def = await PublishOa(team, OaTree(ExtendOa(OaReview("sla", [team.A]), new { sla = config })), action);
            rows.Add(action, long.Parse(Id(await StartOa(def))));
        }
        operations.Trigger(job.Id, default);
        Assert.Empty(store.Rows<OaRecord>().Where(r => r.Action == "TIMEOUT").ToList());
        var tasks = store.Rows<OaTask>().ToList();
        Assert.Equal(5, tasks.Count);
        foreach (var task in tasks)
        {
            Assert.Equal(TimeSpan.FromMinutes(90), task.DueAt - task.ActivatedAt);
            task.DueAt = DateTime.UtcNow.AddMinutes(-2);
            store.Save(task, task.Version);
        }
        operations.Trigger(job.Id, default);
        operations.Trigger(job.Id, default);
        var states = store.Rows<OaInstance>().ToList().ToDictionary(i => i.Id, i => i.Status);
        Assert.Equal("APPROVED", states[rows["AUTO_APPROVE"]]);
        Assert.Equal("REJECTED", states[rows["AUTO_REJECT"]]);
        Assert.Equal("RUNNING", states[rows["REMIND"]]);
        var pending = store.Rows<OaTask>().Where(t => t.Status == "PENDING").ToList().ToDictionary(t => t.InstanceId);
        Assert.Equal(team.B, pending[rows["ESCALATE"]].AssigneeId);
        Assert.Equal(team.C, pending[rows["USER"]].AssigneeId);
        Assert.NotNull(pending[rows["REMIND"]].TimeoutAt);
        Assert.Equal(5, store.Rows<OaRecord>().Count(r => r.Action == "TIMEOUT"));
        Assert.Equal(1, store.Rows<OaRecord>().Count(r => r.Action == "REMIND"));
        var stats = await Call(OaApps + "/statistics");
        Assert.Equal(5, Number(stats, "started"));
        Assert.Equal(50m, stats["approvalRate"]!.GetValue<decimal>());
        Assert.NotNull(stats["averageHours"]);
        Assert.Equal(5, stats["timeouts"]!.AsArray().Count);
        Assert.All(stats["timeouts"]!.AsArray(), r => Assert.Equal(1, Number(r!, "count")));
    }

    private sealed class OaReceiver : HttpMessageHandler, IHttpClientFactory
    {
        public List<(Uri? Url, string Timestamp, string Signature, string EventId, string Payload)> Requests { get; } = [];
        public HttpClient CreateClient(string name) => new(this, false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string Header(string name) => request.Headers.GetValues(name).Single();
            var payload = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri, Header("X-LuXiu-Timestamp"), Header("X-LuXiu-Signature"),
                Header("X-LuXiu-Event-Id"), payload));
            return new(Requests.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Accepted)
                { Content = new StringContent("private-response") };
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaCallbackIsDueInTheCommitSecondWithoutLosingEventPrecision(int kind)
    {
        var team = await OaSetup(kind);
        var draft = OaDraft(team, OaTree(OaReview("step", [team.A])));
        var webhook = new { url = "https://oa.example.org/events", secret = Guid.NewGuid().ToString("N"), events = new[] { "START" } };
        var definition = await Call(OaDefs, ExtendOa(draft, new { webhook }), 201);
        await Call($"{OaDefs}/{Id(definition)}/publish", new { version = Rev(definition) });

        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = OaDatabase(scope, team);
        var store = db.Context;
        services.GetRequiredService<Access>().Load(store.Get<User>(team.Owner), db.Main.Get<Tenant>(store.Owner));
        // 固定在秒的后半段，复现 MySQL 将小数秒四舍五入到下一秒的边界。
        var instant = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).AddMilliseconds(875);
        var clock = new Future(instant);
        var processes = ActivatorUtilities.CreateInstance<OaProcesses>(services, clock);
        processes.Start(new(long.Parse(Id(definition)), 1, "回调测试",
            new() { ["amount"] = JsonSerializer.SerializeToElement(1) }, null, null, null));

        using var fake = new OaReceiver();
        var worker = ActivatorUtilities.CreateInstance<OaDispatcher>(services, fake, clock);
        await worker.Deliver(store, default);
        var first = Assert.Single(fake.Requests);
        Assert.Equal(instant.UtcDateTime, JsonNode.Parse(first.Payload)!["occurredAt"]!.GetValue<DateTime>());
        Assert.Equal("RETRY", store.Rows<OaDelivery>().Single().Status);
        await worker.Deliver(store, default);
        Assert.Single(fake.Requests);
    }

    [Fact]
    public async Task OaCallbacksAreDurableSignedRedactedRetriedAndBoundToPublishedConfiguration()
    {
        var team = await OaSetup(2);
        var url = "https://oa.example.org/events";
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var webhook = new { url, secret, events = new[] { "START", "ARRIVE", "APPROVE", "APPROVED" } };
        var draft = OaDraft(team, OaTree(OaReview("step", [team.Owner])));
        await Call(OaDefs, ExtendOa(draft, new { webhook = webhook with { url = "https://localhost/hook" } }), 400);
        await Call(OaDefs, ExtendOa(draft, new { webhook = webhook with { events = new[] { "OTHER" } } }), 400);
        var row = await Call(OaDefs, ExtendOa(draft, new { webhook }), 201);
        var def = Id(row);
        var path = OaDefs + "/" + def;
        var published = await Call(path + "/publish", new { version = Rev(row) });
        var detail = await Call(path);
        Assert.True(detail["webhook"]!["hasSecret"]!.GetValue<bool>());
        var exported = await Call(path + "/export");
        Assert.Null(exported["webhook"]);
        foreach (var json in new[] { row, published, detail, exported, await Call(path + "/versions/1") })
        {
            Assert.DoesNotContain(secret, json.ToJsonString());
            Assert.DoesNotContain("webhookCipher", json.ToJsonString());
        }
        var edit = webhook with { url = "https://other.example.org/events", secret = "******" };
        await Call(path, ExtendOa(draft, new { webhook = edit, version = 1 }), 400, "PUT");
        await Call(path, ExtendOa(draft, new { webhook = edit with { secret = Guid.NewGuid().ToString("N") }, version = 1 }), method: "PUT");
        var kept = await Call(path, ExtendOa(draft, new { version = 2 }), method: "PUT");
        Assert.Equal(edit.url, (await Call(path))["webhook"]!["url"]!.ToString());
        await Call(path, ExtendOa(draft, new { webhook = (object?)null, version = Rev(kept) }), method: "PUT");
        Assert.Null((await Call(path))["webhook"]);
        var app = await StartOa(def);
        await OaVote(await MyOaTask());
        using var scope = host.Services.CreateScope();
        var db = OaDatabase(scope, team);
        var services = scope.ServiceProvider;
        var clock = new TestClock();
        using var fake = new OaReceiver();
        var worker = new OaDispatcher(db, services.GetRequiredService<OaHooks>(), fake, clock,
            services.GetRequiredService<IConfiguration>(), NullLogger<OaDispatcher>.Instance);
        var store = db.Context;
        Assert.Equal(4, store.Rows<OaDelivery>().Count());
        Assert.DoesNotContain(secret, store.Get<OaDefinition>(long.Parse(def)).WebhookCipher!);
        await worker.Deliver(store, default);
        Assert.Equal(4, fake.Requests.Count);
        Assert.Equal(1, store.Rows<OaDelivery>().Count(d => d.Status == "RETRY"));
        clock.Offset = TimeSpan.FromMinutes(1);
        await worker.Deliver(store, default);
        await worker.Deliver(store, default);
        Assert.Equal(5, fake.Requests.Count);
        Assert.Equal(fake.Requests[0].EventId, fake.Requests[^1].EventId);
        Assert.Equal(fake.Requests[0].Payload, fake.Requests[^1].Payload);
        foreach (var (address, timestamp, signature, id, payload) in fake.Requests)
        {
            Assert.Equal(url, address!.AbsoluteUri);
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(timestamp + "." + payload));
            Assert.Equal("sha256=" + Convert.ToHexStringLower(expected), signature);
            Assert.DoesNotContain("privateText", payload);
            Assert.DoesNotContain("confidential-content", payload);
            var body = JsonNode.Parse(payload)!;
            Assert.Equal(id, body["eventId"]!.ToString());
            Assert.Equal(Id(app), body["instanceId"]!.ToString());
        }
        var result = (await Call(path + "/deliveries"))["items"]!;
        Assert.DoesNotContain(secret, result.ToJsonString());
        Assert.DoesNotContain("payload", result.ToJsonString());
        Assert.DoesNotContain("private-response", result.ToJsonString());
        Assert.All(result.AsArray(), d => Assert.Equal("DELIVERED", d!["status"]!.ToString()));
        Assert.Equal(["503", "202"], OaKeys(Assert.Single(result.AsArray(), d => Number(d!, "attempts") == 2)!["history"]!, "result"));
        await SwitchOa(team, "reviewa");
        await Call(path + "/deliveries", status: 403);
        await OaSetup(1);
        await Call(path + "/deliveries", status: 404);
    }
}
