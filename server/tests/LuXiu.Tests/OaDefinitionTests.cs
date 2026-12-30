using System.Text.Json;
using System.Text.Json.Nodes;
using LuXiu.Core;
using Xunit;

public partial class ApiTests
{
    private static JsonObject ExtendOa(object source, object patch)
    {
        var node = JsonSerializer.SerializeToNode(source)!.AsObject();
        foreach (var (key, value) in JsonSerializer.SerializeToNode(patch)!.AsObject())
            node[key] = value?.DeepClone();
        return node;
    }

    private static string[] OaKeys(JsonNode array, string key) =>
        array.AsArray().Select(item => item![key]!.ToString()).ToArray();

    private static object OaPreviewBody(int amount) => new { processVersion = 1, data = new { amount, category = "ONE" } };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaDictionaryOptionsAreLocalizedAndIsolatedForDesigners(int kind)
    {
        const string path = OaDefs + "/dictionary-options";
        var tenantId = Id(await NewOwner(kind));
        var material = await Call("dict-types", new { code = "oa_material", name = "材料类别",
            sysFlag = "N", isTenant = "Y", orderNo = 0, status = 1 }, 201);
        await Call("dict-types", new { code = "oa_disabled", name = "已停用类别",
            sysFlag = "N", isTenant = "Y", orderNo = 1, status = 2 }, 201);
        await Call("lang-texts/batch", new { entityName = "SysDictType", entityId = Id(material), fieldName = "name",
            translations = new[] { new { langCode = "en-US", content = "Material category" } } }, method: "PUT");

        var posId = await CreatePosition();
        foreach (var (account, permissions) in new[]
        {
            ("viewer", new[] { "oa.definition.view", "dict.view" }),
            ("designer", new[] { "oa.definition.manage" })
        })
        {
            var role = await Call("roles", new { code = account, name = account, dataScope = 4, sortNo = 0,
                status = 1, permissionCodes = permissions }, 201);
            await Call("users", new { account, realName = account, posId, roleIds = new[] { Id(role) },
                employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, status = 1, initialPassword = host.Password }, 201);
        }
        Token(await Call("auth/login", new { tenantId, account = "viewer", password = host.Password }));
        await Call("dict-types");
        Assert.Equal(ErrorCodes.Forbidden, (await Call(path, status: 403))["code"]!.ToString());
        Token(await Call("auth/login", new { tenantId, account = "designer", password = host.Password }));
        await Call("dict-types", status: 403);
        var visible = (await Call("dicts/all")).AsObject();
        Assert.Equal(BuiltInDictionaryCount + 1, visible.Count);
        foreach (var lang in RoundTrip)
        {
            Language(lang);
            var rows = (await Call(path)).AsArray();
            Assert.All(rows, row => Assert.Equal(2, row!.AsObject().Count));
            var names = rows.ToDictionary(row => row!["value"]!.GetValue<string>(), row => row!["label"]!.GetValue<string>());
            Assert.Equal(visible.Select(pair => pair.Key).Order(), names.Keys.Order());
            Assert.DoesNotContain("oa_disabled", names.Keys);
            Assert.Equal(lang == "en-US" ? "Material category" : "材料类别", names["oa_material"]);
            Assert.Equal(lang == "en-US" ? "Approval step type" : "审批节点类型", names["oa_node_type"]);
            Assert.All(names, pair =>
            {
                Assert.False(string.IsNullOrWhiteSpace(pair.Value));
                Assert.NotEqual(pair.Key, pair.Value);
            });
        }

        await Login();
        await Switch(Id(await CreateTenant()));
        Assert.DoesNotContain((await Call(path)).AsArray(), row => row!["value"]!.ToString() == "oa_material");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OaVersionDetailKeepsPublishedPrintNameAfterRenameAndUnbinding(int kind)
    {
        var team = await OaSetup(kind, print: true);
        var nodes = OaTree(OaReview("review", [team.A]));
        var path = $"{OaDefs}/{await PublishOa(team, nodes)}";
        var printPath = $"print-templates/{team.PrintId}";
        var template = await Call(printPath);
        await Call(printPath, new
        {
            code = "oa", name = "新版审批单", status = 1, paperSize = "A4", orientation = "PORTRAIT",
            layoutJson = template["layoutJson"]!.ToString(), version = Rev(template)
        }, method: "PUT");
        await Call(printPath + "/publish", method: "POST");

        async Task PublishRevision(OaTeam binding)
        {
            var draft = (await Call(path))["definition"]!;
            var saved = await Call(path, OaDraft(binding, nodes, version: Rev(draft)), method: "PUT");
            await Call(path + "/publish", new { version = Rev(saved) });
        }
        await PublishRevision(team);
        await PublishRevision(team with { PrintId = null });

        var first = await Call(path + "/versions/1");
        var second = await Call(path + "/versions/2");
        var unbound = await Call(path + "/versions/3");
        Assert.Equal("审批单", first["printTemplateName"]?.GetValue<string>());
        Assert.Equal("新版审批单", second["printTemplateName"]?.GetValue<string>());
        Assert.NotEqual(first["version"]!["printTemplateVersionId"]!.ToString(),
            second["version"]!["printTemplateVersionId"]!.ToString());
        Assert.True(unbound.AsObject().ContainsKey("printTemplateName"));
        Assert.Null(unbound["printTemplateName"]);
        await Login();
        await Call(path + "/versions/1", status: 404);
    }

    [Fact]
    public async Task OaCustomRoutesRoundTripWithoutFormOrMutableVersionAndRejectUnsafeRoutes()
    {
        var team = await OaSetup();
        var tree = new object[]
        {
            new { key = "begin", name = "发起", type = "START" },
            new { key = "check", name = "办理", type = "APPROVAL", mode = "AND", emptyPolicy = "ADMIN",
                selector = new { type = "USER", ids = new[] { team.Owner } } },
            new { key = "end", name = "结束", type = "END" }
        };
        var draft = new { code = "route", name = "通用审批", category = "ONE", status = 1, nodes = tree,
            bindingMode = "CUSTOM_ROUTE", businessType = "DOCUMENT", detailRoute = "/records/{businessKey}" };
        foreach (var route in new[] { "//example.org", "/records/../admin", "https://example.org", "/%2f", "/a\\b" })
            await Call(OaDefs, draft with { detailRoute = route }, 400);
        await Call(OaDefs, ExtendOa(draft, new { formId = team.FormId }), 400);
        var definition = await Call(OaDefs, draft, 201);
        var path = OaDefs + "/" + Id(definition);
        var published = await Call(path + "/publish", new { version = Rev(definition) });
        var start = await Call(path + "/start-form");
        Assert.Empty(start["fields"]!.AsArray());
        Assert.Equal("CUSTOM_ROUTE", start["version"]!["bindingMode"]!.ToString());
        var input = new { title = "test", processVersion = 1, definitionId = Id(definition), data = new { },
            businessKey = "R_20", businessType = "DOCUMENT" };
        await Call(OaApps, input with { businessKey = "../invalid" }, 400);
        await Call(OaApps, input with { businessType = "FAKE" }, 400);
        await Call(OaApps, ExtendOa(input, new { data = new { forbidden = true } }), 400);
        var row = await Call(OaApps, input, 201);
        Assert.Null(row["formId"]);
        Assert.Equal("R_20", row["businessKey"]!.ToString());
        Assert.Equal("/records/R_20", row["detailRoute"]!.ToString());
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask()))["status"]!.ToString());
        var export = await Call(path + "/export");
        await Call(OaDefs + "/import", export, 409);
        export["code"] = "imported";
        var imported = await Call(OaDefs + "/import", export, 201);
        Assert.Equal(0, Number(imported, "publishedVersion"));
        Assert.Equal("/records/{businessKey}", imported["detailRoute"]!.ToString());
        var clone = await Call(path + "/clone", new { version = Rev(definition) + 1, code = "copy", name = "Copy", status = 2 }, 201);
        Assert.Equal("copy", clone["code"]!.ToString());
        Assert.Equal(0, Number(clone, "publishedVersion"));
        Assert.NotEqual(Id(clone), published["definitionId"]!.ToString());
        await Call(path + "/clone", new { version = Rev(definition), code = "stale", name = "Copy", status = 2 }, 409);
        await SwitchOa(team, "reviewa");
        await Call(path + "/export", status: 403);
        await Call(OaDefs + "/import", export, 403);
    }

    [Theory]
    [InlineData("DIRECT_BACK", "second")]
    [InlineData("RESTART", "first")]
    public async Task OaReturnToInitiatorUsesNodeStrategy(string strategy, string resumed)
    {
        var team = await OaSetup();
        var def = await PublishOa(team, OaTree(OaReview("first", [team.Owner]),
            ExtendOa(OaReview("second", [team.Owner]), new { resubmitMode = strategy })));
        var instance = await StartOa(def);
        await OaVote(await MyOaTask(key: "first"));
        var task = await MyOaTask(key: "second");
        var returned = await Call($"{OaTasks}/{Id(task)}/return", new { version = Rev(task), targetNodeKey = "start" });
        await Call($"{OaApps}/{Id(instance)}/resubmit", new { version = Rev(returned), data = new { amount = 20 } });
        await MyOaTask(key: resumed);
    }

    [Fact]
    public async Task OaDirectResubmissionCannotBypassUnfinishedParallelApprovals()
    {
        var team = await OaSetup();
        var fork = new { type = "PARALLEL", name = "并行", key = "fork", branches = new[]
        {
            new { nodes = new object[] { ExtendOa(OaReview("returner", [team.Owner]), new { resubmitMode = "DIRECT_BACK" }) } },
            new { nodes = new object[] { OaReview("sibling", [team.Owner]) } },
            new { nodes = new object[] { OaReview("finished", [team.Owner]) } }
        } };
        var def = await PublishOa(team, OaTree(OaReview("first", [team.Owner]), fork));
        var app = await StartOa(def);
        await OaVote(await MyOaTask(key: "first"));
        await OaVote(await MyOaTask(key: "finished"));
        var before = await MyOaTask(key: "sibling");
        var task = await MyOaTask(key: "returner");
        var returned = await Call($"{OaTasks}/{Id(task)}/return", new { version = Rev(task), targetNodeKey = "start" });
        await Call($"{OaApps}/{Id(app)}/resubmit", new { version = Rev(returned), data = new { amount = 42 } });
        await OaVote(before, status: 409);
        Assert.Equal(2, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        Assert.Equal("RUNNING", (await OaVote(await MyOaTask(key: "returner")))["status"]!.ToString());
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask(key: "sibling")))["status"]!.ToString());
    }
}
