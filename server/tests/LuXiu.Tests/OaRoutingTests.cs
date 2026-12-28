using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task OaInclusiveMatchesEveryTrueLaneAndPreviewIsReadOnlyWithExactAssignees()
    {
        var team = await OaSetup();
        object Lane(int priority, int? minimum, string key, long uid) => new
        {
            priority, conditions = minimum == null ? Array.Empty<object>() :
                new object[] { new { source = "FIELD", field = "amount", @operator = "GE", value = minimum.Value.ToString() } },
            nodes = new[] { OaReview(key, [uid]) }
        };
        var gateway = new { type = "INCLUSIVE", key = "inc", name = "包容", branches = new[]
        {
            Lane(9, null, "fallback", team.C), Lane(2, 50, "second", team.B), Lane(1, 5, "first", team.A)
        }};
        var copy = new { type = "CC", name = "抄送", key = "info", emptyPolicy = "ADMIN",
            selector = new { type = "USER", ids = new[] { team.C } }, fieldPermissions = OaFields() };
        var def = await PublishOa(team, OaTree(gateway, copy));
        var preview = $"{OaDefs}/{def}/preview-route";
        var chain = await Call(preview, OaPreviewBody(88));
        Assert.Equal(["start", "inc", "first", "second", "info", "end"], OaKeys(chain, "nodeKey"));
        Assert.Equal("reviewa", chain[2]!["approvers"]![0]!["name"]!.ToString());
        Assert.Equal("reviewc", chain[4]!["copies"]![0]!["name"]!.ToString());
        Assert.Equal(["start", "inc", "fallback", "info", "end"], OaKeys(await Call(preview, OaPreviewBody(1)), "nodeKey"));
        Assert.Equal(["start", "inc", "first", "info", "end"], OaKeys(await Call(preview, OaPreviewBody(6)), "nodeKey"));
        Assert.Equal(0, Number(await Call(OaApps), "total"));
        var instance = await StartOa(def);
        var path = OaApps + "/" + Id(instance);
        Assert.Equal(2, (await Call(path))["tasks"]!.AsArray().Count);
        await SwitchOa(team, "reviewb");
        Assert.Equal("RUNNING", (await OaVote(await MyOaTask()))["status"]!.ToString());
        await SwitchOa(team, "reviewa");
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask()))["status"]!.ToString());
        await SwitchOa(team, "reviewc");
        var detail = await Call(path);
        Assert.Single(detail["copies"]!.AsArray());
        Assert.Equal("reviewc", detail["copies"]![0]!["recipientName"]!.ToString());
        Assert.Equal("PENDING", GraphProgress(detail)["fallback"]);
    }

    [Fact]
    public async Task OaFormUsersSelfAndRepeatedVotersMatchPreview()
    {
        var team = await OaSetup();
        var schema = """[{"key":"selected","label":"人员","kind":"user","multiple":true,"required":true}]""";
        var form = await Call("form-schemas", new { code = "people", name = "人员", status = 1, schemaJson = schema }, 201);
        await Call($"form-schemas/{Id(form)}/publish", method: "POST");
        object Approval(string key, object selector, object policy) => ExtendOa(
            new { key, type = "APPROVAL", name = key, mode = "AND", selector, emptyPolicy = "ADMIN",
                fieldPermissions = new { selected = "READONLY" } }, policy);
        var self = new { type = "USER", ids = new[] { team.Owner } };
        var nodes = new object[]
        {
            new { key = "start", name = "发起", type = "START", fieldPermissions = new { selected = "EDIT" } },
            Approval("self", self, new { selfPolicy = "AUTO_APPROVE" }),
            Approval("up", self, new { selfPolicy = "MANAGER" }),
            Approval("dynamic", new { type = "FORM_USER", field = "selected" }, new { skipRepeated = true }),
            new { key = "end", name = "结束", type = "END" }
        };
        var def = await PublishOa(team with { FormId = Id(form) }, nodes);
        var data = new { selected = new[] { team.A.ToString(), team.B.ToString() } };
        var chain = await Call($"{OaDefs}/{def}/preview-route", new { processVersion = 1, data });
        Assert.Equal(team.Owner.ToString(), Id(Assert.Single(chain[1]!["autoApproved"]!.AsArray())!));
        Assert.Equal("reviewa", chain[2]!["approvers"]![0]!["name"]!.ToString());
        Assert.Equal("reviewb", Assert.Single(chain[3]!["approvers"]!.AsArray())!["name"]!.ToString());
        Assert.Empty(chain[3]!["autoApproved"]!.AsArray());
        Assert.Equal("reviewa", Assert.Single(chain[3]!["autoSkipped"]!.AsArray())!["name"]!.ToString());
        Assert.Empty(chain[1]!["autoSkipped"]!.AsArray());
        Assert.Empty(chain[1]!["approvers"]!.AsArray());
        Assert.Empty(chain[2]!["autoApproved"]!.AsArray());
        Assert.Empty(chain[2]!["autoSkipped"]!.AsArray());
        var input = new { definitionId = def, processVersion = 1, title = "表单选人", data };
        await Call(OaApps, ExtendOa(input, new { data = new { selected = new[] { team.Member } } }), 400);
        await Call(OaApps, ExtendOa(input, new { data = new { selected = new[] { team.A, team.A } } }), 400);
        var app = await Call(OaApps, input, 201);
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask(key: "up"));
        Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        await SwitchOa(team, "reviewb");
        var result = await OaVote(await MyOaTask(key: "dynamic"));
        Assert.Equal("APPROVED", result["status"]!.ToString());
        var records = OaKeys((await Call(OaApps + "/" + Id(app)))["records"]!, "action");
        Assert.Contains("AUTO_APPROVE", records);
        Assert.Contains("AUTO_SKIP", records);
    }

    [Fact]
    public async Task OaManagerChainsStopAtTheConfiguredRoleOrPosition()
    {
        var team = await OaSetup();
        var chain = new { type = "MANAGER_CHAIN", untilPositionId = team.Position };
        var role = new { type = "MANAGER_CHAIN", untilRoleId = team.Role };
        var def = await PublishOa(team, OaTree(OaReview("role", [], "SEQ", selector: role),
            OaReview("position", [], "SEQ", selector: chain)));
        var steps = await Call($"{OaDefs}/{def}/preview-route", OaPreviewBody(17));
        Assert.All(new[] { 1, 2 }, i => Assert.Equal("reviewa", Assert.Single(steps[i]!["approvers"]!.AsArray())!["name"]!.ToString()));
        var app = await StartOa(def);
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask(Id(app), "role"));
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask(Id(app), "position")))["status"]!.ToString());
    }
}
