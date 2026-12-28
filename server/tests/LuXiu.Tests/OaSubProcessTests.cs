using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private static object OaSub(string key, string id, string mode, string source = "amount") => new
    {
        key, type = "SUB_PROCESS", name = key, subProcess = new { definitionId = id, mode, fieldMap = new { amount = source } }
    };

    private async Task<JsonNode> OaChild(JsonNode parent)
    {
        var detail = await Call($"{OaApps}/{Id(parent)}");
        var link = Assert.Single(detail["children"]!.AsArray())!;
        var child = (await Call($"{OaApps}/{link["instanceId"]}"))["instance"]!;
        Assert.Equal(Id(parent), child["parentInstanceId"]!.ToString());
        Assert.Equal(link["nodeKey"]!.ToString(), child["parentNodeKey"]!.ToString());
        return child;
    }

    [Theory]
    [InlineData("SYNC", 1)]
    [InlineData("ASYNC", 2)]
    public async Task OaChildPinsVersionMapsFieldsAndUsesConfiguredJoin(string mode, int kind)
    {
        var team = await OaSetup(kind);
        var child = await PublishOa(team, OaTree(OaReview("original", [team.A])), "child");
        var parent = await PublishOa(team, OaTree(OaSub("sub", child, mode), OaReview("later", [team.Owner])), "main");
        var childPath = OaDefs + "/" + child;
        var draft = await Call(childPath, OaDraft(team, OaTree(OaReview("revised", [team.B])), "child", 1), method: "PUT");
        await Call(childPath + "/publish", new { version = Rev(draft) });
        var route = await Call($"{OaDefs}/{parent}/preview-route", OaPreviewBody(66));
        Assert.Equal("original", route[1]!["children"]![1]!["nodeKey"]!.ToString());
        Assert.Equal(0, Number(await Call(OaApps), "total"));
        var row = await StartOa(parent, 66);
        var sub = await OaChild(row);
        Assert.Equal(1, Number(sub, "processVersion"));
        var form = (await Call(OaApps + "/" + Id(sub)))["data"]!.AsObject();
        Assert.Single(form);
        Assert.Equal(66, Number(form, "amount"));
        var parentPath = OaApps + "/" + Id(row);
        if (mode == "ASYNC")
            Assert.Equal("APPROVED", (await OaVote(await MyOaTask(Id(row))))["status"]!.ToString());
        else Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        await SwitchOa(team, "reviewa");
        await OaVote(await MyOaTask(Id(sub), "original"), mode == "SYNC" ? "approve" : "reject");
        await SwitchOa(team, "owner");
        if (mode == "SYNC") await OaVote(await MyOaTask(Id(row), "later"));
        var result = await Call(parentPath);
        Assert.Equal("APPROVED", result["instance"]!["status"]!.ToString());
        Assert.Contains("SUB_START", OaKeys(result["records"]!, "action"));
        Assert.Equal(mode == "SYNC", OaKeys(result["records"]!, "action").Contains("SUB_END"));
    }

    [Fact]
    public async Task OaNestedWaitPropagatesRejectionDownstreamCancellationAndBlocksCycles()
    {
        var team = await OaSetup();
        var leaf = await PublishOa(team, OaTree(OaReview("last", [team.Owner])), "leaf");
        var middle = await PublishOa(team, OaTree(OaSub("leaf", leaf, "SYNC")), "middle");
        var root = await PublishOa(team, OaTree(OaSub("middle", middle, "SYNC")), "root");
        var row = await StartOa(root);
        var child = await OaChild(row);
        var grandchild = await OaChild(child);
        await OaVote(await MyOaTask(Id(grandchild)), "reject");
        foreach (var parent in new[] { row, child })
            Assert.Equal("REJECTED", (await Call(OaApps + "/" + Id(parent)))["instance"]!["status"]!.ToString());
        var second = await StartOa(root);
        var secondChild = await OaChild(second);
        var secondGrandchild = await OaChild(secondChild);
        await Call($"{OaApps}/{Id(second)}/withdraw", new { version = Rev(second) });
        foreach (var sub in new[] { secondChild, secondGrandchild })
            Assert.Equal("TERMINATED", (await Call(OaApps + "/" + Id(sub)))["instance"]!["status"]!.ToString());
        Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        var draft = await Call(OaDefs + "/" + leaf,
            OaDraft(team, OaTree(OaSub("loop", root, "SYNC")), "leaf", 1), method: "PUT");
        var error = await Call($"{OaDefs}/{leaf}/publish", new { version = Rev(draft) }, 400);
        Assert.Equal("OA_SUBPROCESS_INVALID", error["code"]!.ToString());
        var other = await OaSetup(2);
        await Call(OaDefs + "/import", OaDraft(other, OaTree(OaSub("foreign", root, "SYNC"))), 400);
    }
}
