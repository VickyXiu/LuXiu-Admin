using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private static Dictionary<string, string> GraphProgress(JsonNode detail) =>
        detail["flowGraph"]!["nodes"]!.AsArray().ToDictionary(n => n!["key"]!.ToString(), n => n!["status"]!.ToString());

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaMonitorOptionsOnlyExposeEligibleApproversAndPublishedTenantProcesses(int kind)
    {
        const string options = OaDefs + "/options?kind=";
        var other = await OaSetup();
        await PublishOa(other, OaTree(OaReview("step", [other.A])), "foreign");
        var team = await OaSetup(kind);
        var tree = OaTree(OaReview("step", [team.A]));
        var active = await PublishOa(team, tree, "current");
        var historical = await PublishOa(team, tree, "historical");
        await StartOa(historical);
        var def = (await Call($"{OaDefs}/{historical}"))["definition"]!;
        await Call($"{OaDefs}/{historical}/status", new { version = Rev(def), status = 2 }, method: "PUT");
        await Call(OaDefs, OaDraft(team, tree, "draft"), 201);

        using var scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<Database>();
        var store = database.For(database.Main.Get<Tenant>(long.Parse(team.Tenant)));
        var disabled = store.Get<User>(team.C);
        disabled.Status = 2;
        store.Save(disabled, disabled.Version);
        var menu = store.Global.Rows<Menu>().First(m => m.PermissionCode == "oa.monitor");
        store.Add(new RoleMenu { RoleId = team.EmptyRole, MenuId = menu.Id });
        store.Add(new UserRole { RoleId = team.EmptyRole, UserId = team.Member });
        await SwitchOa(team, "outsider");

        var approvers = (await Call(options + "APPROVER"))["items"]!.AsArray();
        Assert.Equal(new[] { team.Owner, team.A, team.B }.Order(), approvers.Select(x => long.Parse(Id(x!))).Order());
        var processes = (await Call(options + "PROCESS"))["items"]!.AsArray();
        Assert.Equal(new[] { active, historical }.Order(), processes.Select(x => Id(x!)).Order());
        Assert.Equal(historical, Id(Assert.Single((await Call(options + "PROCESS&keyword=historical"))["items"]!.AsArray())!));
        Assert.Equal(active, Id(Assert.Single((await Call(options + "PROCESS&status=1"))["items"]!.AsArray())!));
        foreach (var resource in new[] { "USER", "CC", "FORM", "PRINT", "ORG", "ROLE", "POSITION" })
            await Call(options + resource, status: 403);
        await Call(OaDefs + "/" + active, status: 403);

        await SwitchOa(team, "reviewa");
        await Call(options + "PROCESS", status: 403);
        await Call(options + "USER");
        await Call(options + "CC");

        var designer = store.Global.Rows<Menu>().First(m => m.PermissionCode == "oa.definition.manage");
        store.Add(new RoleMenu { RoleId = team.Role, MenuId = designer.Id });
        await SwitchOa(team, "reviewa");
        Assert.Equal(active, Id(Assert.Single((await Call(options + "PROCESS"))["items"]!.AsArray())!));
        Assert.Equal(0, Number(await Call(options + "PROCESS&status=2"), "total"));
        await Call(options + "FORM");
    }

    [Fact]
    public async Task OaParticipantsReadTheSameSanitizedGraphWithoutDesignRights()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("first", [team.A]), OaReview("last", [team.Owner])));
        await SwitchOa(team, "reviewb");
        await Call(OaDefs + "/" + def, status: 403);
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        var personal = await Call(path);
        var graph = personal["flowGraph"]!;
        Assert.Equal(new[] { "PASSED", "CURRENT", "PENDING", "PENDING" }, GraphProgress(personal).Values.ToArray());
        Assert.Equal(3, graph["edges"]!.AsArray().Count);
        Assert.Equal(new[] { "edges", "nodes" }, graph.AsObject().Select(p => p.Key).Order().ToArray());
        Assert.All(graph["nodes"]!.AsArray(), n =>
            Assert.Equal(new[] { "key", "name", "status", "type" }, n!.AsObject().Select(p => p.Key).Order().ToArray()));
        Assert.All(graph["edges"]!.AsArray(), e =>
            Assert.All(e!.AsObject(), p => Assert.Contains(p.Key, new[] { "sourceNodeId", "targetNodeId", "branchIndex" })));
        Assert.DoesNotContain(team.A.ToString(), graph.ToJsonString());
        Assert.DoesNotContain("confidential-content", graph.ToJsonString());

        await SwitchOa(team, "reviewa");
        await Call(OaDefs + "/" + def, status: 403);
        var task = await MyOaTask();
        var taskPath = OaTasks + "/" + Id(task);
        var detail = await Call(taskPath);
        Assert.True(JsonNode.DeepEquals(graph, detail["flowGraph"]));
        Assert.DoesNotContain("privateText", detail.ToJsonString());
        await Call(taskPath + "/cc", new { version = Rev(task), recipientIds = new[] { team.C } });
        await SwitchOa(team, "reviewc");
        await Call(OaDefs + "/" + def, status: 403);
        var copy = (await Call(OaTasks + "/cc"))["items"]![0]!["cc"]!;
        var copyPath = OaTasks + "/cc/" + Id(copy);
        var ccDetail = await Call(copyPath);
        Assert.True(JsonNode.DeepEquals(graph, ccDetail["flowGraph"]));
        Assert.Equal("reviewc", copy["recipientName"]!.ToString());
        Assert.Equal("reviewc", ccDetail["copies"]![0]!["recipientName"]!.ToString());
        var record = ccDetail["records"]!.AsArray().Single(r => r!["action"]!.ToString() == "CC")!;
        Assert.Equal("reviewc", record["targetUserName"]!.ToString());
        Assert.Equal(team.C.ToString(), record["targetUserId"]!.ToString());
        Assert.DoesNotContain("privateText", ccDetail.ToJsonString());

        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask());
        await SwitchOa(team, "reviewc");
        var progressed = GraphProgress(await Call(copyPath));
        Assert.Equal("PASSED", progressed["first"]);
        Assert.Equal("CURRENT", progressed["last"]);
        await SwitchOa(team, "owner");
        await OaVote(await MyOaTask(), "reject");
        await SwitchOa(team, "reviewb");
        var rejected = GraphProgress(await Call(path));
        Assert.Equal("REJECTED", rejected["last"]);
        Assert.DoesNotContain("CURRENT", rejected.Values);
        Assert.Equal("PENDING", rejected["end"]);
    }

    [Fact]
    public async Task OaMonitoringIsExplicitReadOnlyAndDoesNotGrantParticipationOrPrinting()
    {
        var team = await OaSetup(print: true);
        var def = await PublishOa(team, OaTree(OaReview("line", [team.A], note: "EDIT")));
        await SwitchOa(team, "reviewb");
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        var monitor = path + "?scope=ALL";
        var all = OaApps + "?scope=ALL";
        Assert.Equal(1, Number(await Call(OaApps + "?scope=MINE"), "total"));
        await Call(all, status: 403);
        await Call(monitor, status: 403);
        await Call(OaApps + "?scope=unexpected", status: 400);
        await SwitchOa(team, "reviewc");
        await Call(path, status: 403);
        await Call(monitor, status: 403);
        await Call(all, status: 403);

        await SwitchOa(team, "owner");
        Assert.Equal(0, Number(await Call(OaApps), "total"));
        var page = await Call(all + "&state=RUNNING&keyword=" + app["serialNo"]);
        Assert.Equal(1, Number(page, "total"));
        Assert.Equal(Id(app), Id(page["items"]![0]!));
        Assert.DoesNotContain("confidential-content", page.ToJsonString());
        Assert.Equal(0, Number(await Call(all + "&state=APPROVED"), "total"));
        await Call(path, status: 403);
        var watched = await Call(monitor);
        Assert.False(watched["canPrint"]!.GetValue<bool>());
        Assert.Empty(watched["selections"]!.AsArray());
        Assert.DoesNotContain("privateText", watched.ToJsonString());
        Assert.DoesNotContain("confidential-content", watched.ToJsonString());
        Assert.Equal(88, Number(watched["data"]!, "amount"));
        Assert.All(watched["fieldPermissions"]!.AsObject(), p => Assert.Equal("READONLY", p.Value!.ToString()));
        Assert.Equal("CURRENT", GraphProgress(watched)["line"]);
        var task = Assert.Single(watched["tasks"]!.AsArray())!;
        await Call(monitor + "&taskId=" + Id(task), status: 400);
        await Call(monitor + "&ccId=1", status: 400);
        await Call(path + "?scope=other", status: 400);
        await Call(path + "/print", status: 403);
        await Call(path + "/withdraw", new { version = Rev(app) }, 403);
        await OaVote(task, status: 403);

        using var serviceScope = host.Services.CreateScope();
        var db = serviceScope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(team.Tenant)));
        var menu = store.Global.Rows<Menu>().First(m => m.Code == "oa.monitor");
        var parent = store.Global.Get<Menu>(menu.ParentId);
        Assert.Equal("oa.instances", parent.Code);
        Assert.False(menu.SuperAdminOnly);
        Assert.Equal("BUTTON", menu.MenuType);
        Assert.Equal("oa.monitor", menu.PermissionCode);
        store.Add(new RoleMenu { RoleId = team.EmptyRole, MenuId = menu.Id });
        store.Add(new UserRole { RoleId = team.EmptyRole, UserId = team.Member });
        await SwitchOa(team, "outsider");
        Assert.Equal(0, Number(await Call(OaApps), "total"));
        Assert.Equal(1, Number(await Call(all), "total"));
        Assert.True(JsonNode.DeepEquals(watched, await Call(monitor)));
        await Call(path, status: 403);
        await Call(OaTasks, status: 403);
        await Call(OaDefs, status: 403);
        await Call(path + "/print", status: 403);
        await OaVote(task, status: 403);
        Assert.Equal(0, Number((await Call("workbench/summary"))["todos"]!, "total"));
    }
}
