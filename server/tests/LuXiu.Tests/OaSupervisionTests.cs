using System.Text;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task OaCommentNotifiesOnlyParticipantsAndDoesNotChangeTaskVersion()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("first", [team.A])));
        var app = await StartOa(def);
        var path = $"{OaApps}/{Id(app)}/comments";
        var content = "请补充说明";
        await Call(path, new { content, mentionUserIds = new[] { team.B } }, 400);
        await Call(path, new { content, mentionUserIds = new[] { team.A, team.A } }, 400);
        await Call(path, new { content = "  " }, 400);
        var row = await Call(path, new { content, mentionUserIds = new[] { team.A } });
        Assert.Equal("reviewa", row["mentions"]![0]!["name"]!.ToString());
        await SwitchOa(team, "reviewb");
        await Call(path, status: 403);
        await Call(path, new { content }, 403);
        await SwitchOa(team, "reviewa");
        var task = await MyOaTask();
        var listed = await Call(path);
        Assert.Equal(content, listed["items"]![0]!["content"]!.ToString());
        await Call(path, new { content = "已确认", mentionUserIds = new[] { team.Owner } });
        await OaVote(task);
        using var scope = host.Services.CreateScope();
        var store = OaDatabase(scope, team).Context;
        var id = long.Parse(Id(row));
        var message = store.Rows<Notification>().Single(m => m.BusinessId == id);
        Assert.Equal(team.A, message.RecipientId);
        Assert.Contains(Id(app), message.TargetPath);
        Assert.Equal("INBOX", message.Channel);
        await OaSetup();
        await Call(path, status: 404);
    }

    [Fact]
    public async Task OaInterventionRequiresMonitorAndReasonAndAuditsEachAction()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("first", [team.A]), OaReview("unvisited", [team.B]),
            OaReview("final", [team.C])));
        var row = await StartOa(def);
        var path = OaApps + "/" + Id(row);
        await SwitchOa(team, "reviewa");
        var task = await MyOaTask();
        var force = new { version = Rev(row), taskId = Id(task), targetUserId = team.B, reason = "人工转办" };
        await Call(path + "/force-transfer", force, 403);
        await Call(path + "/terminate", new { version = Rev(row), reason = "非法终止" }, 403);
        await Call(path + "/jump", new { version = Rev(row), targetNodeKey = "final", reason = "非法跳转" }, 403);
        await SwitchOa(team, "owner");
        await Call(path + "/force-transfer", force with { reason = " " }, 400);
        var moved = await Call(path + "/force-transfer", force);
        await Call(path + "/force-transfer", force, 409);
        await SwitchOa(team, "reviewb");
        var received = await MyOaTask();
        Assert.Equal(Id(task), Id(received));
        await SwitchOa(team, "owner");
        var jump = new { version = Rev(moved), targetNodeKey = "final", reason = "人工跳转" };
        await Call(path + "/jump", jump with { targetNodeKey = "unknown" }, 400);
        var jumped = await Call(path + "/jump", jump);
        await SwitchOa(team, "reviewb");
        await OaVote(received, status: 409);
        await SwitchOa(team, "reviewc");
        await MyOaTask(key: "final");
        await SwitchOa(team, "owner");
        var terminal = await Call(path + "/terminate", new { version = Rev(jumped), reason = "经确认终止" });
        Assert.Equal("TERMINATED", terminal["status"]!.ToString());
        var result = await Call(path + "?scope=ALL");
        Assert.DoesNotContain(result["tasks"]!.AsArray(), t => t!["nodeKey"]!.ToString() == "unvisited");
        Assert.DoesNotContain(result["tasks"]!.AsArray(), t => t!["status"]!.ToString() == "PENDING");
        using var scope = host.Services.CreateScope();
        var store = OaDatabase(scope, team).Context;
        var audited = store.Rows<AuditLog>().Where(x => x.Resource == "OaInstances" && x.StatusCode == 200).ToList();
        foreach (var action in new[] { "FORCE_TRANSFER", "JUMP", "TERMINATE" })
        {
            var item = Assert.Single(result["records"]!.AsArray(), r => r!["action"]!.ToString() == action)!;
            Assert.Equal(team.Owner.ToString(), item["operatorId"]!.ToString());
            Assert.False(string.IsNullOrWhiteSpace(item["comment"]!.ToString()));
            Assert.Contains(audited, a => a.Action == action.Replace("_", ""));
        }
        await OaSetup(2);
        await Call(path + "/force-transfer", force, 404);
    }

    [Fact]
    public async Task OaPrintShowsShanghaiTimeForStartHistoryAndCompletionAcrossMidnight()
    {
        var team = await OaSetup(print: true);
        var definition = await PublishOa(team, OaTree(OaReview("check", [team.Owner])));
        var id = long.Parse(Id(await StartOa(definition)));
        var path = $"{OaApps}/{id}/print";
        Assert.Null((await Call(path))["printData"]!["process"]!["finishedAt"]);
        await OaVote(await MyOaTask());

        using var scope = host.Services.CreateScope();
        var store = OaDatabase(scope, team).Context;
        var start = new DateTime(2026, 12, 26, 12, 30, 16, DateTimeKind.Utc);
        var finish = new DateTime(2026, 12, 26, 16, 0, 1, DateTimeKind.Utc);
        Assert.Equal(1, store.Db.Updateable<OaInstance>()
            .SetColumns(r => r.CreatedAt == start).SetColumns(r => r.FinishedAt == finish)
            .Where(r => r.TenantId == store.Owner && r.Id == id).ExecuteCommand());
        var handled = finish.AddSeconds(-2);
        Assert.True(store.Db.Updateable<OaRecord>().SetColumns(r => r.CreatedAt == handled)
            .Where(r => r.TenantId == store.Owner && r.InstanceId == id).ExecuteCommand() > 0);

        var data = (await Call(path))["printData"]!;
        Assert.Equal("2026-12-26 20:30:16", data["process"]!["createdAt"]!.ToString());
        Assert.Equal("2026-12-27 00:00:01", data["process"]!["finishedAt"]!.ToString());
        Assert.NotEmpty(data["records"]!.AsArray());
        Assert.All(data["records"]!.AsArray(), r => Assert.Equal("2026-12-26 23:59:59", r!["createdAt"]!.ToString()));
    }

    [Fact]
    public async Task OaLedgerAndPrintSourcesExposeOnlyAuthorizedFieldsAndVersionBoundData()
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("item", [team.Owner])));
        var before = await Call(OaApps + "/statistics?definitionId=" + def);
        Assert.Null(before["averageHours"]);
        Assert.Null(before["approvalRate"]);
        var first = await StartOa(def, 49);
        await OaVote(await MyOaTask());
        await StartOa(def, 100);
        await OaVote(await MyOaTask(), "reject");
        var url = OaApps + "/export?definitionId=" + def + "&format=";
        var csv = Encoding.UTF8.GetString(await api.GetByteArrayAsync(url + "csv"));
        Assert.Contains("金额", csv);
        Assert.Contains("类型", csv);
        Assert.Contains("一", csv);
        Assert.Contains(first["serialNo"]!.ToString(), csv);
        Assert.DoesNotContain("confidential-content", csv);
        Assert.DoesNotContain("保密", csv);
        using var stream = new MemoryStream(await api.GetByteArrayAsync(url + "xlsx"));
        var rows = MiniExcelV2.Importers.GetOpenXmlImporter().Query(stream, hasHeaderRow: true)
            .Cast<IDictionary<string, object>>().ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.False(r.ContainsKey("保密")));
        Assert.Equal("49", rows[0]["金额"].ToString());
        var print = await Call("print-templates", new
        {
            paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "source", name = "审批单",
            layoutJson = Hiprint(HiprintText("process.title"), HiprintText("form.category")),
            binding = new { type = "oa", definitionId = def }
        }, 201);
        var template = "print-templates/" + Id(print);
        var args = new { recordId = Id(first) };
        await Call(template + "/preview", new { args.recordId, sampleData = new { form = new { amount = 0 } } }, 400);
        await Call(template + "/publish", method: "POST");
        foreach (var action in new[] { "/preview", "/render" })
        {
            var data = (await Call(template + action, args))["printData"]!;
            Assert.Equal(first["serialNo"]!.ToString(), data["process"]!["serialNo"]!.ToString());
            Assert.Equal("一", data["form"]!["category"]!.ToString());
            Assert.Contains(data["records"]!.AsArray(), r => r!["nodeName"]!.ToString() == "item");
        }
        await SwitchOa(team, "reviewb");
        await Call(url + "xlsx", status: 403);
        await Call(OaApps + "/statistics", status: 403);
        await OaSetup();
        await Call(url + "xlsx", status: 404);
        await Call(OaApps + "/statistics?definitionId=" + def, status: 404);
    }
}
