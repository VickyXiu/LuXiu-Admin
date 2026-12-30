using System.Text.Json;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private const string OaDefs = "oa/definitions";
    private const string OaApps = "oa/instances";
    private const string OaTasks = "oa/tasks";
    private const string OaAgents = "oa/delegates";
    private const string OaSchema = """
        [{"key":"amount","label":"金额","kind":"integer","required":true,"min":0,"max":100000},
         {"key":"category","label":"类型","kind":"select","options":[{"label":"一","value":"ONE"},{"label":"二","value":"TWO"}]},
         {"key":"note","label":"说明","kind":"text","max":120},
         {"key":"privateText","label":"保密","kind":"text"}]
        """;

    private sealed record OaTeam(string Tenant, long Owner, long A, long B, long C, long Member, long Role,
        long Position, long Org, long EmptyRole, string FormId, string? PrintId);

    private async Task SwitchOa(OaTeam team, string account) =>
        Token(await Call("auth/login", new { tenantId = team.Tenant, account, password = host.Password }));

    private static object OaFields(string note = "READONLY") => new
    {
        amount = "READONLY", category = "READONLY", note, privateText = "HIDDEN"
    };

    private static object OaReview(string key, long[] ids, string mode = "AND", int? ratio = null,
        string policy = "ADMIN", object? selector = null, string note = "READONLY") => new
    {
        key, name = key, type = "APPROVAL", selector = selector ?? new { type = "USER", ids },
        mode, ratio, emptyPolicy = policy, fieldPermissions = OaFields(note)
    };

    private static object[] OaTree(params object[] middle) =>
    [
        new { key = "start", name = "申请", type = "START",
            fieldPermissions = new { amount = "EDIT", category = "EDIT", note = "EDIT", privateText = "EDIT" } },
        .. middle,
        new { key = "end", name = "结束", type = "END" }
    ];

    private static object OaDraft(OaTeam team, object[] nodes, string code = "approval", int? version = null) =>
        new { code, name = "审批流程", status = 1, category = "ONE", bindingMode = "FORM_SCHEMA", formId = team.FormId,
            printTemplateId = team.PrintId, nodes, version };

    private async Task<string> PublishOa(OaTeam team, object[] nodes, string code = "approval")
    {
        var row = await Call(OaDefs, OaDraft(team, nodes, code), 201);
        await Call($"{OaDefs}/{Id(row)}/publish", new { version = Number(row, "version") });
        return Id(row);
    }

    private async Task<JsonNode> StartOa(string definitionId, int amount = 88, int processVersion = 1, object? selections = null,
        string category = "ONE", int expected = 201) =>
        await Call(OaApps, new
        {
            title = $"申请-{amount}", definitionId, processVersion, selections,
            data = new { amount, category, note = "<example>", privateText = "confidential-content" }
        }, expected);

    private static int Rev(JsonNode item) => Number(item, "version");
    private async Task<JsonNode> MyOaTask(string? instance = null, string? key = null)
    {
        var rows = (await Call(OaTasks + "?state=PENDING"))["items"]!.AsArray();
        var matches = rows.Select(r => r!["task"]!).Where(t =>
            (instance == null || t["instanceId"]!.ToString() == instance) && (key == null || t["nodeKey"]!.ToString() == key));
        return Assert.Single(matches);
    }

    private async Task<JsonNode> OaVote(JsonNode task, string action = "approve", int status = 200) =>
        await Call($"{OaTasks}/{Id(task)}/{action}", new { version = Rev(task), comment = "已核对" }, status);

    private async Task<JsonNode> OaAssign(JsonNode task, string action, long targetUserId, int status = 200) =>
        await Call($"{OaTasks}/{Id(task)}/{action}", new { version = Rev(task), targetUserId }, status);

    private async Task<OaTeam> OaSetup(int kind = 1, bool print = false)
    {
        var tenant = await NewOwner(kind);
        var tenantId = Id(tenant);
        using var scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<Database>();
        var store = database.For(database.Main.Get<Tenant>(long.Parse(tenantId)));
        var owner = store.Rows<User>().First(u => u.AccountType == 888);
        var group = store.Effective<DictType>().First(t => t.Code == "oa_process_category");
        Assert.NotNull(group);
        Assert.Equal(0, store.Rows<DictItem>().Count(i => i.DictTypeId == group.Id));
        var role = store.Atomic(() =>
        {
            foreach (var value in new[] { "ONE", "TWO" })
                store.Add(new DictItem { DictTypeId = group.Id, Value = value, Label = value, Status = 1 });
            var row = store.Add(new Role { Code = "review", Name = "Reviewer", Status = 1, DataScope = 4 });
            var menus = store.Global.Rows<Menu>().Where(m => m.PermissionCode.StartsWith("oa.")).ToList();
            Assert.Contains(menus, m => m.PermissionCode == "oa.task.approve");
            store.AddRange(menus.Where(m => m.PermissionCode != "oa.monitor" && !m.PermissionCode.StartsWith("oa.definition.", StringComparison.Ordinal))
                .Select(m => new RoleMenu { MenuId = m.Id, RoleId = row.Id }));
            return row;
        });
        var emptyRole = store.Add(new Role { Code = "empty", Name = "Empty", Status = 1, DataScope = 4 });
        var pos = store.Add(new Position { Code = "audit", Name = "Audit", Status = 1 });
        var other = store.Add(new Position { Code = "other", Name = "Other", Status = 1 });
        long Add(string account, long? manager, long position, bool reviewer = true)
        {
            var u = new User
            {
                RealName = account, Account = account, OrgId = owner.OrgId, ManagerUserId = manager,
                PosId = position, Status = 1, AccountType = 777, EmployeeStatus = "ACTIVE", EmploymentType = "FULL_TIME"
            };
            Input.Password(u, host.Password, false, 8);
            store.Add(u);
            if (reviewer) store.Add(new UserRole { RoleId = role.Id, UserId = u.Id });
            return u.Id;
        }
        var c = Add("reviewc", null, other.Id);
        var b = Add("reviewb", c, other.Id);
        var a = Add("reviewa", b, pos.Id);
        var member = Add("outsider", null, other.Id, false);
        owner.ManagerUserId = a;
        owner.PosId = other.Id;
        store.Save(owner, owner.Version);
        var org = store.Get<Organization>(owner.OrgId);
        org.LeaderUserId = c;
        store.Save(org, org.Version);
        var form = Id(await Call("form-schemas", new { code = "request", name = "表单", status = 1, schemaJson = OaSchema }, 201));
        await Call($"form-schemas/{form}/publish", method: "POST");
        string? template = null;
        if (print)
        {
            template = Id(await Call("print-templates", new
            {
                paperSize = "A4", orientation = "PORTRAIT", status = 1, code = "oa", name = "审批单",
                layoutJson = Hiprint(HiprintText("form.note"), HiprintText("process.serialNo"))
            }, 201));
            await Call($"print-templates/{template}/publish", method: "POST");
        }
        return new(tenantId, owner.Id, a, b, c, member, role.Id, pos.Id, owner.OrgId, emptyRole.Id, form, template);
    }

    [Fact]
    public async Task OaPublishLocksVersionsAndNodeAccessAndPrintAcrossDraftChanges()
    {
        var team = await OaSetup(print: true);
        var def = await PublishOa(team, OaTree(OaReview("line", [team.A], note: "EDIT")));
        var old = await StartOa(def);
        var path = $"{OaDefs}/{def}";
        var oldPath = $"{OaApps}/{Id(old)}";
        Assert.Equal("RUNNING", old["status"]!.ToString());
        var serial = old["serialNo"]!.GetValue<string>();
        Assert.Matches(@"^OA-[0-9]{8}-[A-Z2-9]{12}$", serial);
        Assert.DoesNotContain(Id(old), serial);
        Assert.Equal(team.FormId, old["formId"]!.ToString());
        Assert.Equal(1, Number(old, "formVersion"));
        Assert.Equal(1, Number(await Call(OaDefs + "/available"), "total"));
        Assert.Equal(4, (await Call(path + "/start-form"))["fields"]!.AsArray().Count);
        foreach (var kind in new[] { "FORM", "PRINT", "USER", "POSITION", "ORG", "ROLE" })
            Assert.True(Number(await Call(OaDefs + "/options?kind=" + kind), "total") > 0);
        Assert.Equal(4, (await Call(OaDefs + "/forms/" + team.FormId + "/fields")).AsArray().Count);
        var conflict = await Call(path + "?version=1", status: 409, method: "DELETE");
        Assert.Equal("OA_DEFINITION_IN_USE", conflict["code"]!.ToString());
        var form = await Call("form-schemas/" + team.FormId);
        await Call("form-schemas/" + team.FormId, new
        {
            code = "request", name = "表单", status = 1, version = Rev(form),
            schemaJson = OaSchema.Replace("金额", "新版金额")
        }, method: "PUT");
        var originalVersion = await Call(path + "/versions/1");
        Assert.Equal("金额", originalVersion["fields"]![0]!["label"]!.ToString());
        await Call($"form-schemas/{team.FormId}/publish", method: "POST");
        var updated = await Call(path, OaDraft(team, OaTree(OaReview("new", [team.B])), version: 1), method: "PUT");
        await Call(path + "/publish", new { version = Rev(updated) });
        await Call(path + "/publish", new { version = Rev(updated) }, 409);
        await StartOa(def, expected: 409);
        var current = await StartOa(def, processVersion: 2);
        Assert.Equal(2, Number(await Call(OaApps + "?state=RUNNING&keyword=申请"), "total"));
        Assert.Equal(1, Number(await Call(OaDefs + "?keyword=approval&category=ONE"), "total"));
        Assert.NotEqual(old["serialNo"]!.ToString(), current["serialNo"]!.ToString());
        Assert.Equal(2, Number(current, "formVersion"));
        Assert.Equal("新版金额", (await Call(path + "/start-form"))["fields"]![0]!["label"]!.ToString());
        Assert.Equal(2, Number(await Call(path + "/versions"), "total"));
        Assert.True(JsonNode.DeepEquals(originalVersion, await Call(path + "/versions/1")));
        await SwitchOa(team, "reviewa");
        var mine = await MyOaTask();
        Assert.Equal(1, Number(await Call(OaTasks + "?state=PENDING&keyword=申请"), "total"));
        Assert.Equal(Id(old), mine["instanceId"]!.ToString());
        var task = $"{OaTasks}/{Id(mine)}";
        var detail = await Call(task);
        Assert.Equal("金额", detail["fields"]![0]!["label"]!.ToString());
        Assert.Equal("CURRENT", GraphProgress(detail)["line"]);
        Assert.DoesNotContain("new", GraphProgress(detail).Keys);
        Assert.DoesNotContain("privateText", detail.ToJsonString());
        Assert.DoesNotContain("confidential-content", detail.ToJsonString());
        Assert.DoesNotContain("stateJson", detail.ToJsonString());
        var print = await Call(oldPath + "/print?taskId=" + Id(mine));
        Assert.Equal(serial, print["printData"]!["process"]!["serialNo"]!.ToString());
        Assert.Equal("&lt;example&gt;", print["printData"]!["form"]!["note"]!.ToString());
        Assert.DoesNotContain("confidential-content", print.ToJsonString());
        Assert.Contains("panels", print["layoutJson"]!.ToString());
        await Call(task + "/approve", new { version = Rev(mine), data = new { privateText = "leak" } }, 400);
        await Call(task + "/approve", new { version = Rev(mine), data = new { amount = 88 } }, 400);
        await Call(task + "/approve", new { version = Rev(mine), data = new { note = "checked" } });
        await OaVote(mine, status: 409);
        await SwitchOa(team, "reviewb");
        await Call(oldPath, status: 403);
        await Call(oldPath + "/print", status: 403);
        await Call(path, status: 403);
        var result = await OaVote(await MyOaTask(), "reject");
        Assert.Equal("REJECTED", result["status"]!.ToString());
        await SwitchOa(team, "owner");
        Assert.Equal("checked", (await Call(oldPath))["data"]!["note"]!.ToString());
        Assert.Equal(2, Number(await Call("notifications?businessType=OA_FINISHED"), "total"));
        var disabled = await Call(path + "/status", new { version = Rev(updated) + 1, status = 2 }, method: "PUT");
        await StartOa(def, processVersion: 2, expected: 409);
        await Call(path + "/status", new { version = 0, status = 1 }, 409, "PUT");
        await Call(path + "?version=" + Rev(disabled), method: "DELETE");
        await Call(path, status: 404);
        var archived = await Call(oldPath);
        Assert.Equal("APPROVED", archived["instance"]!["status"]!.ToString());
        Assert.All(GraphProgress(archived).Values, state => Assert.Equal("PASSED", state));
    }

    [Theory]
    [InlineData("OR", 1)]
    [InlineData("AND", 3)]
    [InlineData("SEQ", 3)]
    [InlineData("RATIO", 2)]
    public async Task OaModesTallyRealVotesAndCloseTheOtherTasks(string mode, int votes)
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("vote", [team.A, team.B, team.C], mode, mode == "RATIO" ? 66 : null)));
        var app = await StartOa(def);
        var path = OaApps + "/" + Id(app);
        var initial = (await Call(path))["tasks"]!.AsArray();
        Assert.Equal(mode == "SEQ" ? 1 : 3, initial.Count(t => t!["status"]!.ToString() == "PENDING"));
        await SwitchOa(team, "reviewb");
        await OaVote(initial[0]!, status: 403);
        if (mode == "SEQ")
        {
            await Call(OaTasks + "/" + Id(initial[1]!), status: 403);
            await OaVote(initial[1]!, status: 409);
        }
        for (var index = 0; index < votes; index++)
        {
            await SwitchOa(team, new[] { "reviewa", "reviewb", "reviewc" }[index]);
            var task = await MyOaTask();
            Assert.Equal(index + 1 == votes ? "APPROVED" : "RUNNING", (await OaVote(task))["status"]!.ToString());
            Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        }
        var all = (await Call(path))["tasks"]!.AsArray();
        Assert.Equal(votes, all.Count(t => t!["status"]!.ToString() == "APPROVED"));
        Assert.Equal(3 - votes, all.Count(t => t!["status"]!.ToString() == "CANCELLED"));
    }
}
