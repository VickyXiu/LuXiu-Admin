using System.Text.Json;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1, new[] { 1, 4, 6, 8 })]
    [InlineData(2, new[] { 12, 16, 18, 24 })]
    public async Task OaGridSpansSurvivePublicationAndRespectVisibilityInDetailsAndPrint(int kind, int[] spans)
    {
        var team = await OaSetup(kind, print: true);
        var fields = JsonNode.Parse(OaSchema)!.AsArray();
        for (var i = 0; i < fields.Count; i++) fields[i]!["span"] = spans[i];
        var form = await Call("form-schemas", new { code = "grid", name = "栅格", status = 1, schemaJson = fields.ToJsonString() }, 201);
        await Call($"form-schemas/{Id(form)}/publish", method: "POST");
        Assert.True(JsonNode.DeepEquals(fields, await Call($"{OaDefs}/forms/{Id(form)}/fields")));

        var def = await PublishOa(team with { FormId = Id(form) }, OaTree(OaReview("review", [team.A])));
        Assert.True(JsonNode.DeepEquals(fields, (await Call($"{OaDefs}/{def}/versions/1"))["fields"]));
        Assert.True(JsonNode.DeepEquals(fields, (await Call($"{OaDefs}/{def}/start-form"))["fields"]));
        var instance = await StartOa(def);
        var path = $"{OaApps}/{Id(instance)}";
        Assert.True(JsonNode.DeepEquals(fields, (await Call(path))["fields"]));

        await SwitchOa(team, "reviewa");
        var task = await MyOaTask();
        var detail = await Call($"{OaTasks}/{Id(task)}");
        Assert.Equal(spans[..3], detail["fields"]!.AsArray().Select(f => f!["span"]!.GetValue<int>()));
        Assert.DoesNotContain("privateText", detail.ToJsonString());
        var data = (await Call($"{path}/print?taskId={Id(task)}"))["printData"]!["form"]!;
        Assert.Equal("&lt;example&gt;", data["note"]!.ToString());
        Assert.Null(data["privateText"]);
        Assert.Null(data["span"]);
    }

    [Fact]
    public async Task OaPublicationRejectsBadBindingsCyclesAndIncompleteRules()
    {
        var team = await OaSetup();
        var counter = 0;
        var valid = OaReview("check", [team.A]);
        async Task Invalid(object[] nodes, string error, OaTeam? t = null)
        {
            var def = await Call(OaDefs, OaDraft(t ?? team, nodes, "bad" + ++counter), 201);
            var path = $"{OaDefs}/{Id(def)}";
            var fault = await Call(path + "/publish", new { version = Rev(def) }, 400);
            Assert.Equal(error, fault["code"]!.ToString());
            Assert.Equal(0, Number(await Call(path + "/versions"), "total"));
            await Call(path + "/start-form", status: 409);
        }
        var form = await Call("form-schemas", new { code = "draft", name = "Draft", status = 1, schemaJson = OaSchema }, 201);
        await Invalid(OaTree(valid), "OA_FORM_INVALID", team with { FormId = Id(form) });
        // 历史异常快照仍须经过 OA 自身的校验，新版本的通用表单入口已阻止此类写入。
        using (var scope = host.Services.CreateScope())
        {
            var store = OaDatabase(scope, team).Context;
            var legacy = store.Get<FormSchema>(long.Parse(Id(form)));
            legacy.PublishedVersion = 1;
            var fields = JsonNode.Parse(OaSchema)!.AsArray();
            fields[0]!["span"] = 25;
            legacy.PublishedSchemaJson = fields.ToJsonString();
            store.Save(legacy, legacy.Version);
        }
        await Invalid(OaTree(valid), ErrorCodes.OaFormInvalid, team with { FormId = Id(form) });
        var template = await Call("print-templates", new
        {
            status = 1, paperSize = "A4", orientation = "PORTRAIT", code = "draft", name = "Draft", layoutJson = Hiprint()
        }, 201);
        await Invalid(OaTree(valid), "OA_PRINT_INVALID", team with { PrintId = Id(template) });
        await Invalid([valid], "OA_FLOW_INVALID");
        await Invalid(OaTree(valid, valid), "OA_FLOW_INVALID");
        await Invalid(OaTree(OaReview("check", [team.A], "RATIO", 0)), "OA_FLOW_INVALID");
        await Invalid(OaTree(OaReview("check", [team.A], "OR", 90)), "OA_FLOW_INVALID");
        await Invalid(OaTree(OaReview("check", [team.A], note: "WRITE")), "OA_FIELD_INVALID");
        await Invalid(OaTree(OaReview("check", [0])), "OA_ASSIGNEE_INVALID");
        await Invalid(OaTree(OaReview("check", [team.Member])), "OA_ASSIGNEE_INVALID");
        foreach (var patch in new object[]
        {
            new { signatureRequired = true, selfPolicy = "AUTO_APPROVE" },
            new { skipRepeated = true, signatureRequired = true },
            new { selfPolicy = "DENY_UNKNOWN" }, new { resubmitMode = "SKIP" }, new { candidatePool = true },
            new { allowedActions = new[] { "APPROVE", "APPROVE" } },
            new { allowedActions = new[] { "APPROVE", "CLAIM" } }
        }) await Invalid(OaTree(ExtendOa(valid, patch)), "OA_FLOW_INVALID");
        foreach (var sla in new object[]
        {
            new { hours = 0, action = "AUTO_REJECT" }, new { hours = 1.0001m, action = "REMIND" },
            new { hours = 1, action = "ESCALATE" },
            new { hours = 1, action = "ESCALATE", escalateTo = "USER", targetUserId = team.Member },
            new { hours = 1, action = "REMIND", escalateTo = "MANAGER" }
        }) await Invalid(OaTree(ExtendOa(valid, new { sla })), "OA_SLA_INVALID");
        await Invalid(OaTree(ExtendOa(valid, new { signatureRequired = true, sla = new { hours = 1, action = "AUTO_APPROVE" } })),
            "OA_SLA_INVALID");
        var eligible = await Call(OaDefs + "/options?kind=APPROVER");
        Assert.DoesNotContain(eligible["items"]!.AsArray(), i => Id(i!) == team.Member.ToString());
        Assert.Contains(eligible["items"]!.AsArray(), i => Id(i!) == team.A.ToString());
        await Invalid(OaTree(OaReview("check", [], selector: new { type = "MANAGER", levels = 0 })), "OA_ASSIGNEE_INVALID");
        await Invalid(OaTree(OaReview("check", [team.A], policy: "UNKNOWN")), "OA_ASSIGNEE_INVALID");
        object Route(int priority, object rule) => new
        {
            key = "gate", name = "Gate", type = "CONDITION",
            branches = new object[]
            {
                new { priority, conditions = new[] { rule }, nodes = new[] { valid } },
                new { priority = 2, conditions = Array.Empty<object>(), nodes = new[] { OaReview("else", [team.B]) } }
            }
        };
        await Invalid(OaTree(Route(1, new { source = "FIELD", field = "invalid", @operator = "GT", value = "5" })), "OA_CONDITION_INVALID");
        await Invalid(OaTree(Route(2, new { source = "FIELD", field = "amount", @operator = "GT", value = "5" })), "OA_CONDITION_INVALID");
        await Invalid(OaTree(Route(1, new { source = "DICT", field = "category", @operator = "EQ", value = "ONE", dictCode = "unknown" })), "OA_CONDITION_INVALID");
        var draft = JsonSerializer.SerializeToNode(OaDraft(team, OaTree(valid)))!;
        draft["nodes"]![1]!["next"] = "start";
        await Call(OaDefs, draft, 400);
        draft["nodes"]![1]!.AsObject().Remove("next");
        draft["category"] = "missing";
        Assert.Equal("OA_CATEGORY_INVALID", (await Call(OaDefs, draft, 400))["code"]!.ToString());
        draft["category"] = "ONE";
        draft.AsObject().Remove("status");
        await Call(OaDefs, draft, 400);
        Assert.Equal(0, Number(await Call(OaDefs + "/available"), "total"));
        var id = await PublishOa(team, OaTree(valid));
        await StartOa(id, category: "INVALID", expected: 400);
        await Call(OaApps, new { title = "wrong", definitionId = id, processVersion = 1, data = new { amount = 1.5 } }, 400);
        await Call(OaApps, new { title = "wrong", definitionId = id, processVersion = 1, data = new { other = "extra" } }, 400);
        await Call(OaApps, new { title = "wrong", definitionId = id, processVersion = 1, data = new { } }, 400);
        Assert.Equal(0, Number(await Call(OaApps), "total"));
    }

    [Fact]
    public async Task OaSharedAndIndependentTenantsCannotReadOrActOnOtherApprovals()
    {
        var first = await OaSetup();
        var def = await PublishOa(first, OaTree(OaReview("line", [first.Owner])));
        var instance = await StartOa(def);
        var task = await MyOaTask();
        var agent = await Call(OaAgents, new
        {
            agentId = first.A, startsAt = DateTime.UtcNow, endsAt = DateTime.UtcNow.AddDays(1), status = 1
        }, 201);
        foreach (var type in new[] { 1, 2 })
        {
            var second = await OaSetup(type);
            await Call(OaDefs + "/" + def, status: 404);
            await Call(OaDefs + "/" + def + "/start-form", status: 404);
            await StartOa(def, expected: 404);
            await Call(OaApps + "/" + Id(instance), status: 404);
            Assert.Equal(0, Number(await Call(OaApps + "?scope=ALL"), "total"));
            await Call(OaApps + "/" + Id(instance) + "?scope=ALL", status: 404);
            await Call(OaTasks + "/" + Id(task), status: 404);
            await OaVote(task, status: 404);
            await Call(OaAgents + "/" + Id(agent) + "?version=0", status: 404, method: "DELETE");
            Assert.Equal(0, Number(await Call(OaTasks), "total"));
            Assert.Equal(0, Number(await Call(OaAgents), "total"));
            Assert.Equal(0, Number((await Call("workbench/summary"))["todos"]!, "total"));
            Assert.Equal(0, Number(await Call("notifications?businessType=OA_APPROVAL"), "total"));
            var invalid = await Call(OaDefs, OaDraft(second, OaTree(OaReview("other", [first.A])), "notlocal"), 201);
            await Call($"{OaDefs}/{Id(invalid)}/publish", new { version = Rev(invalid) }, 400);
            await Call(OaDefs, OaDraft(first, OaTree(OaReview("local", [second.Owner])), "foreignform"), 404);
            var local = await PublishOa(second, OaTree(OaReview("line", [second.Owner])));
            var other = await StartOa(local);
            Assert.NotEqual(Id(instance), Id(other));
            var monitored = await Call(OaApps + "?scope=ALL");
            Assert.Equal(1, Number(monitored, "total"));
            Assert.Equal(Id(other), Id(monitored["items"]![0]!));
            Assert.Equal("CURRENT", GraphProgress(await Call(OaApps + "/" + Id(other) + "?scope=ALL"))["line"]);
            Assert.Equal(1, Number((await Call("workbench/summary"))["todos"]!, "total"));
            await OaVote(await MyOaTask());
        }
        await SwitchOa(first, "owner");
        Assert.Equal(1, Number(await Call(OaApps), "total"));
        Assert.Equal("RUNNING", (await Call(OaApps + "/" + Id(instance)))["instance"]!["status"]!.ToString());
        Assert.Equal(Id(task), Id(await MyOaTask()));
        await OaVote(task);
    }

    [Theory]
    [InlineData(1, "zh-CN")]
    [InlineData(1, "en-US")]
    [InlineData(2, "zh-CN")]
    [InlineData(2, "en-US")]
    public async Task OaMenusAndInboxTypesMatchTenantLanguageBundle(int kind, string language)
    {
        await NewOwner(kind);
        Language(language);
        var texts = (await Call($"languages/{language}/bundle"))["texts"]!.AsObject();
        var menus = texts.Where(p => p.Key == "menu.oa" || p.Key.StartsWith("menu.oa.", StringComparison.Ordinal))
            .ToDictionary(p => p.Key["menu.".Length..], p => p.Value!.GetValue<string>());
        Assert.NotEmpty(menus);

        foreach (var endpoint in new[] { "roles/grantable-menus", "menus/my" })
        {
            var group = Flatten(await Call(endpoint)).Single(m => m["code"]!.ToString() == "oa");
            var nodes = Flatten(group["children"]!).Prepend(group);
            var titles = nodes.ToDictionary(m => m["code"]!.ToString(), m => m["title"]!.ToString());
            if (endpoint == "roles/grantable-menus") Assert.Equal(menus.Keys.Order(), titles.Keys.Order());
            Assert.All(titles, pair => Assert.Equal(menus[pair.Key], pair.Value));
        }

        var businessKeys = texts.Select(p => p.Key).Where(k => k.StartsWith("business.OA_", StringComparison.Ordinal));
        Assert.Equal(InboxService.ApprovalTypes.Select(type => "business." + type).Order(), businessKeys.Order());
    }

    [Fact]
    public async Task OaApplicationContractUsesOnlyCurrentTenantAndHidesPrivatePersistenceFields()
    {
        var document = JsonNode.Parse(await api.GetStringAsync("/swagger/v1/swagger.json"))!;
        var paths = document["paths"]!.AsObject();
        Assert.Equal(57, paths.Where(p => p.Key.StartsWith("/api/v1/oa/", StringComparison.Ordinal))
            .Sum(p => p.Value!.AsObject().Count));
        var schemas = document["components"]!["schemas"]!;
        Assert.Contains("oa.definition.manage", paths["/api/v1/oa/definitions/dictionary-options"]!["get"]!["description"]!.ToString());
        var dictionaryFields = schemas["OaDictionaryOption"]!["properties"]!.AsObject();
        Assert.Equal(new[] { "label", "value" }, dictionaryFields.Select(f => f.Key).Order());
        Assert.All(dictionaryFields, f => Assert.Equal("string", f.Value!["type"]!.ToString()));
        foreach (var name in new[] { "OaInstance", "OaVersion", "OaDefinition", "FormSchema", "OaDelivery", "OaComment", "OaRecord" })
        {
            var fields = schemas[name]!["properties"]!.AsObject();
            foreach (var key in new[] { "dataJson", "stateJson", "formJson", "nodesJson", "publishedSchemaJson",
                         "webhookCipher", "secret", "payload", "childrenJson", "attachmentIdsJson", "historyJson", "mentionsJson" })
                Assert.False(fields.ContainsKey(key));
        }
        Assert.Contains(schemas["OaDefinitionInput"]!["required"]!.AsArray(), x => x!.ToString() == "bindingMode");
        foreach (var field in new[] { "flowGraph", "actionPolicy", "children" })
            Assert.NotNull(schemas["OaInstanceDetail"]!["properties"]![field]);
        foreach (var field in new[] { "attachmentIds", "signatureFileId", "targetUserName" })
            Assert.NotNull(schemas["OaRecord"]!["properties"]![field]);
        Assert.NotNull(schemas["OaCc"]!["properties"]!["recipientName"]);
        Assert.Equal("string", schemas["OaVersionDetail"]!["properties"]!["printTemplateName"]!["type"]!.ToString());
        foreach (var field in new[] { "approvers", "autoApproved", "autoSkipped" })
            Assert.Equal("#/components/schemas/OaPerson", schemas["OaRouteStep"]!["properties"]![field]!["items"]!["$ref"]!.ToString());
        foreach (var endpoint in new[] { "jump", "terminate", "force-transfer" })
            Assert.Contains("oa.monitor", paths["/api/v1/oa/instances/{id}/" + endpoint]!["post"]!["description"]!.ToString());
        foreach (var url in new[] { "/api/v1/oa/instances", "/api/v1/oa/instances/{id}" })
        {
            var operation = paths[url]!["get"]!;
            Assert.Contains(operation["parameters"]!.AsArray(), p => p!["name"]!.ToString() == "scope");
            Assert.Contains("oa.monitor", operation["description"]!.ToString());
        }
        var required = schemas["OaStartInput"]!["required"]!.AsArray();
        Assert.Contains(required, s => s!.ToString() == "data");
        Assert.Contains(required, s => s!.ToString() == "processVersion");
        foreach (var path in new[] { OaApps, OaTasks, OaDefs, OaAgents, OaDefs + "/dictionary-options" })
            await Call(path, status: 401);
        foreach (var url in new[] { "/oa/tasks?taskId=", "/oa/tasks?ccId=", "/oa/instances?detail=" })
        {
            Assert.True(DeliveryRules.Safe(url + "12"));
            Assert.False(DeliveryRules.Safe(url + "12&goto=elsewhere"));
            Assert.False(DeliveryRules.Safe(url + "0"));
        }
        var errors = ErrorCatalog.All.Where(p => p.Key.StartsWith("OA_", StringComparison.Ordinal)).ToArray();
        Assert.Equal(28, errors.Length);
        Assert.All(errors, p =>
        {
            Assert.Matches(@"[\u4e00-\u9fff]", p.Value.Chinese);
            Assert.DoesNotMatch(@"[\u4e00-\u9fff]", p.Value.English);
            Assert.False(string.IsNullOrWhiteSpace(p.Value.English));
        });
    }
}
