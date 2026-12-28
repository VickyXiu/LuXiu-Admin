using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using LuXiu.Core;
using LuXiu.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task OaTaskActionsPreserveOriginalVoteAndSynchronizeMessagesAndWorkbench()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("review", [team.A])));
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        var reminded = await Call(path + "/remind", new { version = Rev(app) });
        var refused = await Call(path + "/remind", new { version = Rev(reminded) }, 429);
        Assert.Equal("OA_REMIND_LIMITED", refused["code"]!.ToString());
        await SwitchOa(team, "reviewa");
        var task = await MyOaTask();
        var todos = (await Call("workbench/summary"))["todos"]!;
        Assert.Equal(1, Number(todos, "total"));
        var todo = Assert.Single(todos["items"]!.AsArray())!;
        Assert.Equal("OA_APPROVAL", todo["businessType"]!.ToString());
        Assert.Equal(Id(task), todo["businessId"]!.ToString());
        Assert.Equal("/oa/tasks?taskId=" + Id(task), todo["targetPath"]!.ToString());
        Assert.Equal(1, Number(await Call("notifications?businessType=OA_REMINDER"), "total"));
        Assert.Equal(1, Number(await Call("notifications?businessType=OA_APPROVAL"), "total"));
        await Call($"{OaTasks}/{Id(task)}/cc", new { version = Rev(task), recipientIds = new[] { team.C } });
        await OaVote(task, status: 409);
        task = await MyOaTask();
        await OaAssign(task, "delegate", team.Member, 400);
        await OaAssign(task, "delegate", team.B);
        Assert.Equal(0, Number((await Call("workbench/summary"))["todos"]!, "total"));
        await SwitchOa(team, "reviewb");
        var delegated = await MyOaTask();
        Assert.Equal("DELEGATE", delegated["kind"]!.ToString());
        Assert.Equal("RUNNING", (await OaVote(delegated))["status"]!.ToString());
        await SwitchOa(team, "reviewa");
        var resumed = await MyOaTask();
        Assert.Equal(Id(task), Id(resumed));
        await OaAssign(resumed, "transfer", team.C);
        await OaVote(resumed, status: 403);
        await SwitchOa(team, "reviewc");
        var cc = (await Call(OaTasks + "/cc?unread=true"))["items"]![0]!["cc"]!;
        var read = $"{OaTasks}/cc/{Id(cc)}/read";
        Assert.Equal(1, Number(await Call("notifications?businessType=OA_CC&unreadOnly=true"), "total"));
        var asCopy = await Call(path + "?ccId=" + Id(cc));
        Assert.DoesNotContain("confidential-content", asCopy.ToJsonString());
        Assert.True(JsonNode.DeepEquals(asCopy, await Call(OaTasks + "/cc/" + Id(cc))));
        Assert.NotNull((await Call(read, method: "PUT"))["readAt"]);
        await Call(read, method: "PUT");
        Assert.Equal(0, Number(await Call("notifications?businessType=OA_CC&unreadOnly=true"), "total"));
        Assert.Equal(1, Number(await Call(OaTasks + "/cc?unread=false"), "total"));
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask()))["status"]!.ToString());
        var history = (await Call(path))["records"]!.AsArray();
        foreach (var name in new[] { "START", "REMIND", "CC", "DELEGATE", "RESUME", "TRANSFER", "APPROVED", "CC_READ" })
            Assert.Single(history, r => r!["action"]!.ToString() == name);
        await SwitchOa(team, "reviewa");
        await Call(read, status: 403, method: "PUT");
        await SwitchOa(team, "outsider");
        await Call(OaTasks, status: 403);
        await Call(path, status: 403);
        await Call(OaDefs + "/available", status: 403);
        Assert.Equal(0, Number((await Call("workbench/summary"))["todos"]!, "total"));
        using var scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<Database>();
        var store = database.For(database.Main.Get<Tenant>(long.Parse(team.Tenant)));
        var events = store.Rows<AuditLog>().Where(x => x.Resource == "OaTasks" && x.StatusCode == 200).ToList();
        Assert.Contains(events, e => e.Action == "DELEGATE");
        Assert.Contains(events, e => e.Action == "APPROVE");
        Assert.DoesNotContain(events, e => e.ChangesJson?.Contains("confidential-content") == true);
    }

    [Fact]
    public async Task OaSignersBeforeAfterAndRemovalAreBoundToTheCurrentBatch()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("check", [team.A])));
        var path = OaApps + "/" + Id(await StartOa(def));
        await SwitchOa(team, "reviewa");
        var original = await MyOaTask();
        await OaAssign(original, "add-before", team.A, 400);
        await OaAssign(original, "add-before", team.B);
        var detail = await Call(path);
        var blocked = detail["tasks"]![0]!;
        var extra = detail["tasks"]![1]!;
        Assert.Equal("BLOCKED", blocked["status"]!.ToString());
        await OaVote(blocked, status: 409);
        await Call($"{OaTasks}/{Id(blocked)}/remove-sign", new { version = Rev(blocked), targetTaskId = Id(extra) });
        await OaAssign(await MyOaTask(), "add-before", team.B);
        await SwitchOa(team, "reviewb");
        var before = await MyOaTask();
        Assert.Equal("PRE_SIGN", before["kind"]!.ToString());
        await OaVote(before);
        await SwitchOa(team, "reviewa");
        await OaAssign(await MyOaTask(), "add-after", team.C);
        var vote = await MyOaTask();
        await Call($"{OaTasks}/{Id(vote)}/remove-sign", new { version = Rev(vote), targetTaskId = Id(before) }, 400);
        Assert.Equal("RUNNING", (await OaVote(vote))["status"]!.ToString());
        await SwitchOa(team, "reviewc");
        var after = await MyOaTask();
        Assert.Equal("POST_SIGN", after["kind"]!.ToString());
        Assert.Equal("APPROVED", (await OaVote(after))["status"]!.ToString());
        Assert.Single((await Call(path))["tasks"]!.AsArray(), t => t!["status"]!.ToString() == "REMOVED");
    }

    [Fact]
    public async Task OaConditionalPriorityAndParallelJoinUsePublishedRulesAndStarterSelections()
    {
        var team = await OaSetup();
        object Lane(int priority, object[] conditions, string key, long uid) => new
        {
            priority, conditions, nodes = new[] { OaReview(key, [uid]) }
        };
        var branch = new
        {
            key = "route", name = "分派", type = "CONDITION",
            branches = new[]
            {
                Lane(30, [], "catchall", team.C),
                Lane(20, [new { source = "FIELD", field = "amount", @operator = "GE", value = "50" }], "normal", team.B),
                Lane(10, [
                    new { source = "FIELD", field = "amount", @operator = "GT", value = "80" },
                    new { source = "DICT", field = "category", @operator = "EQ", value = "ONE", dictCode = "oa_process_category" },
                    new { source = "ORG", @operator = "EQ", value = team.Org.ToString() },
                    new { source = "POSITION", @operator = "NE", value = team.Position.ToString() }
                ], "special", team.A)
            }
        };
        var fork = new
        {
            key = "fork", name = "并行", type = "PARALLEL",
            branches = new[]
            {
                new { nodes = new[] { OaReview("custom", [], selector: new { type = "SELF_SELECT" }) } },
                new { nodes = new[] { OaReview("leader", [], selector: new { type = "ORG_LEADER" }) } }
            }
        };
        var copy = new
        {
            key = "copy", name = "抄送", type = "CC", selector = new { type = "USER", ids = new[] { team.C } },
            emptyPolicy = "ADMIN", fieldPermissions = OaFields()
        };
        var def = await PublishOa(team, OaTree(branch, fork, copy, OaReview("final", [team.Owner])));
        var choice = new { custom = new[] { team.B } };
        await StartOa(def, expected: 400);
        await StartOa(def, selections: new { custom = new long[] { -1 } }, expected: 400);
        foreach (var (amount, category, expected) in new[] { (75, "ONE", "normal"), (98, "TWO", "normal"), (20, "ONE", "catchall") })
        {
            var other = await StartOa(def, amount, selections: choice, category: category);
            var p = OaApps + "/" + Id(other);
            Assert.Equal(expected, (await Call(p))["tasks"]![0]!["nodeKey"]!.ToString());
            Assert.Equal("WITHDRAWN", (await Call(p + "/withdraw", new { version = Rev(other) }))["status"]!.ToString());
        }
        var app = await StartOa(def, selections: choice);
        var path = OaApps + "/" + Id(app);
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask(key: "special"));
        await SwitchOa(team, "reviewb");
        var custom = await MyOaTask(key: "custom");
        var parallel = await Call(path);
        Assert.Equal(2, parallel["tasks"]!.AsArray().Count(t => t!["status"]!.ToString() == "PENDING"));
        var graph = GraphProgress(parallel);
        Assert.Equal("PASSED", graph["special"]);
        Assert.Equal("PENDING", graph["normal"]);
        Assert.Equal("PENDING", graph["catchall"]);
        Assert.Equal("PASSED", graph["fork"]);
        Assert.Equal("CURRENT", graph["custom"]);
        Assert.Equal("CURRENT", graph["leader"]);
        Assert.DoesNotContain("conditions", parallel["flowGraph"]!.ToJsonString());
        Assert.DoesNotContain("selector", parallel["flowGraph"]!.ToJsonString());
        await OaVote(custom);
        Assert.DoesNotContain((await Call(path))["tasks"]!.AsArray(), t => t!["nodeKey"]!.ToString() == "final");
        await SwitchOa(team, "reviewc");
        var lead = await MyOaTask(key: "leader");
        var allowed = (await Call($"{OaTasks}/{Id(lead)}/return-nodes")).AsArray();
        Assert.DoesNotContain(allowed, n => n!["key"]!.ToString() == "custom");
        await OaVote(lead);
        Assert.Equal(1, Number(await Call(OaTasks + "/cc"), "total"));
        await SwitchOa(team, "owner");
        var done = await OaVote(await MyOaTask(key: "final"));
        Assert.Equal("APPROVED", done["status"]!.ToString());
        Assert.Equal(4, (await Call(path))["tasks"]!.AsArray().Count);
    }

    [Fact]
    public async Task OaFreeReturnReopensOnlyVisitedNodesAndStarterCanResubmitOrWithdraw()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("first", [team.A]), OaReview("second", [team.B])));
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        await SwitchOa(team, "reviewa");
        var first = await MyOaTask();
        await OaVote(first);
        await SwitchOa(team, "reviewb");
        var second = await MyOaTask();
        var taskPath = $"{OaTasks}/{Id(second)}";
        Assert.Equal(new[] { "start", "first" }, (await Call(taskPath + "/return-nodes")).AsArray().Select(n => n!["key"]!.ToString()));
        await Call(taskPath + "/return", new { version = Rev(second), targetNodeKey = "second" }, 400);
        await Call(taskPath + "/return", new { version = Rev(second), targetNodeKey = "first" });
        await SwitchOa(team, "reviewa");
        var again = await MyOaTask();
        Assert.NotEqual(Id(first), Id(again));
        var rewound = GraphProgress(await Call(path));
        Assert.Equal("CURRENT", rewound["first"]);
        Assert.Equal("PENDING", rewound["second"]);
        Assert.Equal(1, Number(await Call("notifications?businessType=OA_RETURN"), "total"));
        await OaVote(first, status: 409);
        var returned = await Call($"{OaTasks}/{Id(again)}/return", new { version = Rev(again), targetNodeKey = "start" });
        Assert.Equal("RETURNED", returned["status"]!.ToString());
        Assert.Equal("CURRENT", GraphProgress(await Call(path))["start"]);
        await Call(path + "/resubmit", new { version = Rev(returned), data = new { amount = 55 } }, 403);
        await SwitchOa(team, "owner");
        await Call($"{OaDefs}/{def}?version=1", status: 409, method: "DELETE");
        await Call(path + "/resubmit", new { version = Rev(returned), data = new { amount = -1 } }, 400);
        var resumed = await Call(path + "/resubmit", new { version = Rev(returned), data = new { amount = 55 } });
        Assert.Equal(55, Number((await Call(path))["data"]!, "amount"));
        Assert.Equal("CURRENT", GraphProgress(await Call(path))["first"]);
        Assert.Equal(Id(app), Id(resumed));
        await Call(path + "/withdraw", new { version = Rev(returned) }, 409);
        await Call(path + "/withdraw", new { version = Rev(resumed) });
        Assert.DoesNotContain("CURRENT", GraphProgress(await Call(path)).Values);
        await SwitchOa(team, "reviewa");
        Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        var last = (await Call(path))["tasks"]!.AsArray().Last()!;
        Assert.Equal("CANCELLED", last["status"]!.ToString());
        await OaVote(last, status: 409);
    }

    [Fact]
    public async Task OaSelectionUsesActiveAssignmentsManagerChainAndAllThreeEmptyPolicies()
    {
        var team = await OaSetup();
        var empty = new { type = "ROLE", ids = new[] { team.EmptyRole } };
        var def = await PublishOa(team, OaTree(
            OaReview("skip", [], policy: "AUTO_PASS", selector: empty),
            OaReview("admin", [], policy: "ADMIN", selector: empty),
            OaReview("up", [], policy: "MANAGER", selector: empty),
            OaReview("position", [], selector: new { type = "POSITION", ids = new[] { team.Position } }),
            OaReview("manager", [], selector: new { type = "MANAGER", levels = 2 }),
            OaReview("chain", [], mode: "SEQ", selector: new { type = "MANAGER_CHAIN", levels = 3 }),
            OaReview("role", [], mode: "OR", selector: new { type = "ROLE", ids = new[] { team.Role } })));
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        Assert.Contains((await Call(path))["records"]!.AsArray(), r => r!["action"]!.ToString() == "AUTO_PASS");
        await OaVote(await MyOaTask(key: "admin"));
        foreach (var (account, key) in new[]
        {
            ("reviewa", "up"), ("reviewa", "position"), ("reviewb", "manager"),
            ("reviewa", "chain"), ("reviewb", "chain"), ("reviewc", "chain")
        })
        {
            await SwitchOa(team, account);
            await OaVote(await MyOaTask(key: key));
        }
        var tasks = (await Call(path))["tasks"]!.AsArray();
        Assert.Equal(3, tasks.Count(t => t!["nodeKey"]!.ToString() == "role" && t["status"]!.ToString() == "PENDING"));
        var current = await MyOaTask(key: "role");
        Assert.Equal("APPROVED", (await OaVote(current))["status"]!.ToString());
    }

    [Fact]
    public async Task OaAbsenceProxyResolvesAtActivationRejectsCyclesAndCannotCrossOwner()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("line", [team.A])));
        await SwitchOa(team, "reviewa");
        var now = DateTime.UtcNow;
        object Rule(long agentId, int version = 0, int status = 1) =>
            new { agentId, startsAt = now.AddHours(-1), endsAt = now.AddHours(1), status, version };
        await Call(OaAgents, Rule(team.A), 400);
        await Call(OaAgents, Rule(team.Member), 400);
        var row = await Call(OaAgents, Rule(team.B), 201);
        await Call(OaAgents, Rule(team.C), 409);
        var path = OaAgents + "/" + Id(row);
        await SwitchOa(team, "reviewb");
        await Call(OaAgents, Rule(team.A), 400);
        await Call(path + "?version=0", status: 403, method: "DELETE");
        Assert.Equal(0, Number(await Call(OaAgents), "total"));
        await SwitchOa(team, "owner");
        var app = await StartOa(def);
        await SwitchOa(team, "reviewb");
        var task = await MyOaTask();
        Assert.Equal(team.A.ToString(), task["originalUserId"]!.ToString());
        Assert.Equal(team.B.ToString(), task["assigneeId"]!.ToString());
        await OaVote(task);
        Assert.Contains((await Call(OaApps + "/" + Id(app)))["records"]!.AsArray(), r => r!["action"]!.ToString() == "AUTO_DELEGATE");
        await SwitchOa(team, "reviewa");
        var stopped = await Call(path, Rule(team.B, Rev(row), 2), method: "PUT");
        await Call(path + "?version=0", status: 409, method: "DELETE");
        await Call(path + "?version=" + Rev(stopped), method: "DELETE");
        await SwitchOa(team, "owner");
        await StartOa(def);
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask());
    }

    [Fact]
    public async Task OaConcurrentApprovalsCommitExactlyOneTransition()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("line", [team.A]), OaReview("next", [team.C])));
        var app = await StartOa(def);
        await SwitchOa(team, "reviewa");
        var task = await MyOaTask();
        var path = $"{OaTasks}/{Id(task)}/approve";
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => api.PostAsJsonAsync(path, new { version = Rev(task) })));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        var detail = await Call(OaApps + "/" + Id(app));
        Assert.Single(detail["records"]!.AsArray(), r => r!["action"]!.ToString() == "APPROVE");
        Assert.Single(detail["tasks"]!.AsArray(), r => r!["nodeKey"]!.ToString() == "next");
        await SwitchOa(team, "reviewc");
        Assert.Equal(1, Number(await Call("notifications?businessType=OA_APPROVAL"), "total"));
    }
}
