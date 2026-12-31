using Elsa.Workflows;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaBookmarksSurviveRecreatedRunnerAndRollbackWithoutResumingOtherBranches(int kind)
    {
        var team = await OaSetup(kind);
        var fork = new
        {
            type = "PARALLEL", name = "并行核对", key = "checks",
            branches = new[]
            {
                new { nodes = new[] { OaReview("financial", [team.Owner, team.A]) } },
                new { nodes = new[] { OaReview("legal", [team.Owner]) } }
            }
        };
        var def = await PublishOa(team, OaTree(fork, OaReview("director", [team.Owner])));
        var application = await StartOa(def);
        var id = long.Parse(Id(application));
        var first = await MyOaTask(key: "financial");

        // 模拟服务进程重建。新引擎只拿数据库发布版和 Elsa 状态，不能访问原引擎的任何内存数据。
        var services = new ServiceCollection().AddLogging();
        services.AddOaWorkflows();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true, ValidateOnBuild = true
        });
        await using var engine = provider.CreateAsyncScope();
        var workflows = engine.ServiceProvider.GetRequiredService<OaWorkflowService>();
        using var scope = host.Services.CreateScope();
        var db = OaDatabase(scope, team);
        var store = db.Context;
        scope.ServiceProvider.GetRequiredService<Access>().Load(store.Get<User>(team.Owner), db.Main.Get<Tenant>(store.Owner));
        var processes = ActivatorUtilities.CreateInstance<OaProcessService>(scope.ServiceProvider, workflows);

        OaInstance Read() => store.Get<OaInstance>(id);
        var initial = Read();
        var state = workflows.Read(initial);
        Assert.Equal(WorkflowSubStatus.Suspended, state.Workflow!.SubStatus);
        Assert.Equal(initial.ProcessVersionId.ToString(), state.Workflow.DefinitionVersionId);
        Assert.Equal(new[] { "financial", "legal" }, state.Current.Order());
        Assert.Equal(2, state.References("batch").Count());
        Assert.DoesNotContain("confidential-content", initial.StateJson);
        Assert.DoesNotContain("stateJson", application.ToJsonString());
        var legal = state.Bookmarks.Single(bookmark => bookmark.Metadata!["node"] == "legal").Id;
        var taskId = long.Parse(Id(first));
        var vote = new OaApproveInput(Rev(first), "已复核", null, null, null);

        var error = Assert.Throws<InvalidOperationException>(() => store.Atomic<bool>(() =>
        {
            processes.Approve(taskId, vote);
            Assert.NotEqual(initial.StateJson, Read().StateJson);
            throw new InvalidOperationException("rollback");
        }));
        Assert.Equal("rollback", error.Message);
        Assert.Equal(initial.StateJson, Read().StateJson);
        Assert.Equal("PENDING", store.Get<OaTask>(taskId).Status);
        processes.Approve(taskId, vote);
        var voted = workflows.Read(Read());
        Assert.Equal(2, voted.Bookmarks.Count());
        Assert.Contains(voted.Bookmarks, bookmark => bookmark.Id == legal);
        Assert.Equal(state.References("batch").Order(), voted.References("batch").Order());

        await OaVote(await MyOaTask(key: "legal"));
        Assert.Equal(new[] { "financial" }, workflows.Read(Read()).Current);
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask(key: "financial"));
        Assert.Equal(new[] { "director" }, workflows.Read(Read()).Current);
        var final = store.Rows<OaTask>().Single(task => task.InstanceId == id && task.NodeKey == "director");
        Assert.Equal("APPROVED", processes.Approve(final.Id, vote with { Version = final.Version }).Status);
        var finished = workflows.Read(Read());
        Assert.Empty(finished.Bookmarks);
        Assert.Equal(WorkflowSubStatus.Finished, finished.Workflow!.SubStatus);
    }

    [Fact]
    public async Task OaForcedTransferResumesOnlyTheSelectedParallelBranch()
    {
        var team = await OaSetup();
        var fork = new
        {
            type = "PARALLEL", name = "并行复核", key = "checks",
            branches = new[] { "finance", "legal" }.Select(key => new { nodes = new[] { OaReview(key, [team.Owner]) } })
        };
        var row = await StartOa(await PublishOa(team, OaTree(fork)));
        var id = Id(row);
        using var scope = host.Services.CreateScope();
        var store = OaDatabase(scope, team).Context;
        var workflows = scope.ServiceProvider.GetRequiredService<OaWorkflowService>();
        OaCheckpoint Read() => workflows.Read(store.Get<OaInstance>(long.Parse(id)));
        var before = Read().Bookmarks.ToArray();
        Assert.Equal(2, before.Length);
        var key = before[1].Metadata!["node"];
        var target = await MyOaTask(id, key);
        await Call($"{OaApps}/{id}/force-transfer", new
        {
            version = Rev(row), taskId = Id(target), targetUserId = team.A, reason = "调整复核人"
        });
        var after = Read();
        Assert.Contains(after.Bookmarks, b => b.Id == before[0].Id);
        Assert.DoesNotContain(after.Bookmarks, b => b.Id == before[1].Id);
        Assert.Equal("RUNNING", (await OaVote(await MyOaTask(id, before[0].Metadata!["node"])))["status"]!.ToString());
        await SwitchOa(team, "reviewa");
        var reassigned = await MyOaTask(id, key);
        Assert.Equal(Id(target), Id(reassigned));
        Assert.Equal("APPROVED", (await OaVote(reassigned))["status"]!.ToString());
    }

    [Fact]
    public async Task OaNestedPreviewKeepsBranchOrderAndApprovedEditsCannotRerouteAnActiveJoin()
    {
        var team = await OaSetup();
        object Lane(int priority, string? threshold, params object[] nodes) => new
        {
            priority, nodes, conditions = threshold == null ? Array.Empty<object>() :
                new object[] { new { source = "FIELD", field = "amount", @operator = "GE", value = threshold } }
        };
        var editor = ExtendOa(OaReview("check", [team.Owner]), new
        {
            fieldPermissions = new { amount = "EDIT", category = "READONLY", note = "READONLY", privateText = "HIDDEN" }
        });
        var gate = new
        {
            key = "route", name = "复核", type = "INCLUSIVE",
            branches = new[]
            {
                Lane(2, "50", OaReview("legal", [team.Owner])),
                Lane(1, "10", editor, OaReview("finance", [team.Owner])),
                Lane(3, null, OaReview("other", [team.Owner]))
            }
        };
        var def = await PublishOa(team, OaTree(gate));
        var preview = await Call($"{OaDefs}/{def}/preview-route", OaPreviewBody(88));
        Assert.Equal(["start", "route", "check", "finance", "legal", "end"], OaKeys(preview, "nodeKey"));
        Assert.Equal("[1,0]", preview[1]!["branches"]!.ToJsonString());

        var id = Id(await StartOa(def));
        using var scope = host.Services.CreateScope();
        var app = OaDatabase(scope, team).Context.Get<OaInstance>(long.Parse(id));
        var state = scope.ServiceProvider.GetRequiredService<OaWorkflowService>().Read(app);
        Assert.Equal(new[] { "check", "legal" }, state.Current.Order());
        Assert.All(state.Workflow!.ActivityExecutionContexts,
            activity => Assert.False(activity.ActivityState?.ContainsKey("Cases") == true));
        Assert.Contains(state.Workflow.ActivityExecutionContexts,
            activity => activity.Properties.ContainsKey("ScheduledActivityIds"));
        var first = await MyOaTask(id, "check");
        var legal = await MyOaTask(id, "legal");
        await Call($"{OaTasks}/{Id(first)}/approve", new { version = Rev(first), data = new { amount = 1 } });
        Assert.Equal(Id(legal), Id(await MyOaTask(id, "legal")));
        Assert.Equal("RUNNING", (await OaVote(await MyOaTask(id, "finance")))["status"]!.ToString());
        Assert.Equal("APPROVED", (await OaVote(legal))["status"]!.ToString());
        Assert.Equal("PENDING", GraphProgress(await Call($"{OaApps}/{id}"))["other"]);
    }
}
