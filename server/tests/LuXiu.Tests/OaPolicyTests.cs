using System.Text.Json;
using LuXiu.Application;
using LuXiu.Core;
using Xunit;

public sealed class OaPolicyTests
{
    [Fact]
    public void NestedLaneTailsReconnectToTheirActualSuccessorWithoutLeakingRules()
    {
        static OaNodeInput Node(string key, string type, params OaBranch[] branches) =>
            new(key, key, type, null, null, null, null, null, branches);
        OaNodeInput[] tree =
        [
            Node("start", "START"),
            Node("fork", "PARALLEL",
                new(null, null, [Node("one", "APPROVAL"), Node("route", "CONDITION",
                    new(1, [new("FIELD", "cost", "GT", "123456", null)], [Node("two", "APPROVAL")]),
                    new(2, [], [Node("three", "APPROVAL")]))]),
                new(null, null, [Node("four", "APPROVAL")])),
            Node("join", "CC"), Node("end", "END")
        ];
        var row = new OaInstance { Status = "RUNNING" };
        var workflow = new Elsa.Workflows.State.WorkflowState();
        foreach (var key in new[] { "two", "four" })
            workflow.Bookmarks.Add(new() { Metadata = new Dictionary<string, string> { ["node"] = key, ["batch"] = "987654" } });
        var checkpoint = new OaCheckpoint(workflow, new()
        {
            Completed = ["start", "one"], Branches = { ["route"] = [0], ["fork"] = [0, 1] }
        });
        var graph = OaGraphProjectionService.Create(tree, row, [], checkpoint);
        Assert.Equal(9, graph.Nodes.Length);
        Assert.Equal(10, graph.Edges.Length);
        Assert.Contains(new OaGraphEdge("fork", "one", 0), graph.Edges);
        Assert.Contains(new OaGraphEdge("fork", "four", 1), graph.Edges);
        Assert.Contains(new OaGraphEdge("one", "route", null), graph.Edges);
        Assert.Contains(new OaGraphEdge("route", "two", 0), graph.Edges);
        Assert.Contains(new OaGraphEdge("route", "three", 1), graph.Edges);
        foreach (var terminal in new[] { "two", "three", "four" })
            Assert.Contains(new OaGraphEdge(terminal, "join", null), graph.Edges);
        Assert.Contains(new OaGraphEdge("join", "end", null), graph.Edges);
        var json = OaFlowService.Write(graph);
        Assert.DoesNotContain("123456", json);
        Assert.DoesNotContain("987654", json);
        Assert.DoesNotContain("cost", json);
        Assert.Equal(new[] { "two", "four" }, graph.Nodes.Where(n => n.Status == OaGraphStatus.Current).Select(n => n.Key));
    }

    [Theory]
    [InlineData("OR", null, 0, 3, false)]
    [InlineData("OR", null, 1, 3, true)]
    [InlineData("AND", null, 2, 3, false)]
    [InlineData("SEQ", null, 3, 3, true)]
    [InlineData("RATIO", 66, 2, 3, true)]
    [InlineData("RATIO", 67, 2, 3, false)]
    [InlineData("RATIO", 100, 2, 3, false)]
    [InlineData("RATIO", 50, 1, 2, true)]
    public void CountsOnlyActualVotesWithoutRounding(string mode, int? ratio, int votes, int total, bool expected) =>
        Assert.Equal(expected, OaFlowService.Passed(mode, ratio, votes, total));

    [Theory]
    [InlineData("GT", "11.9", true)]
    [InlineData("LT", "12.1", true)]
    [InlineData("GE", "12", true)]
    [InlineData("LE", "12", true)]
    [InlineData("EQ", "12", true)]
    [InlineData("NE", "12", false)]
    public void NumericConditionsUseValuesAndDoNotMatchMissingData(string op, string value, bool expected)
    {
        var condition = new OaCondition("FIELD", "count", op, value, null);
        Assert.Equal(expected, OaGatewayService.Bind(condition, new() { ["count"] = JsonSerializer.SerializeToElement(12) }, new())());
        Assert.False(OaGatewayService.Bind(condition, [], new())());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(18)]
    [InlineData(24)]
    public void GridSpanPreservesExplicitNullAndValidWidths(int? span)
    {
        var json = JsonSerializer.Serialize(new[] { new { key = "x", label = "标题", kind = "text", span } });
        var form = new OaFormService(json);
        Assert.Equal(span, form.Fields["x"].Span);
        var field = Assert.Single(form.Visible(new() { ["x"] = "READONLY" }));
        Assert.Equal(span, field.GetProperty("span").Deserialize<int?>());
    }

    [Fact]
    public void OmittedGridSpanStaysAbsent()
    {
        var form = new OaFormService("""[{"key":"x","label":"标题","kind":"text"}]""");
        Assert.Null(form.Fields["x"].Span);
        var field = Assert.Single(form.Visible(new() { ["x"] = "EDIT" }));
        Assert.False(field.TryGetProperty("span", out _));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("25")]
    [InlineData("1.5")]
    [InlineData("12.0")]
    [InlineData("\"12\"")]
    [InlineData("true")]
    public void InvalidGridSpanRaisesFormError(string raw)
    {
        var schema = $$"""[{"key":"x","label":"标题","kind":"text","span":{{raw}}}]""";
        Assert.Equal(ErrorCodes.OaFormInvalid, Assert.Throws<Fault>(() => new OaFormService(schema)).Code);
    }

    [Fact]
    public void FieldTypesAreValidatedAndHiddenDataIsNeverProjected()
    {
        var form = new OaFormService("""
            [{"key":"when","kind":"date","label":"日期","required":true},
             {"key":"approved","kind":"switch","label":"开关","required":true},
             {"key":"codes","kind":"select","label":"选项","multiple":true,
              "options":[{"label":"可选","value":"ok"},{"label":"禁用","value":"off","disabled":true}]},
             {"key":"hidden","kind":"text","label":"保密"}]
            """);
        var node = new OaNodeInput("start", "Start", "START", null, null, null, null,
            new() { ["when"] = "EDIT", ["approved"] = "EDIT", ["codes"] = "EDIT", ["hidden"] = "HIDDEN" }, null);
        form.ValidateAccess(node);
        var permitted = OaFormService.Permissions(node, false);
        Assert.All(permitted, item => Assert.Equal("READONLY", item.Value));
        Assert.Equal(3, form.Visible(permitted).Length);
        var data = OaFlowService.Read<Dictionary<string, JsonElement>>("""{"when":"2028-02-29","approved":false,"codes":["ok"]}""");
        form.Apply(node, [], data);
        foreach (var change in new[]
        {
            """{"when":"2027-02-29"}""", """{"approved":0}""", """{"codes":["off"]}""",
            """{"codes":["ok","ok"]}""", """{"hidden":"not authorized"}""", """{"approved":null}"""
        })
            Assert.Throws<Fault>(() => form.Apply(node, new(data), OaFlowService.Read<Dictionary<string, JsonElement>>(change)));
    }

    [Theory]
    [InlineData("""[{"key":"__proto__","label":"x","kind":"text"}]""")]
    [InlineData("""[{"key":"x","label":"x","kind":"number","formatter":"invalid"}]""")]
    [InlineData("""[{"key":"x","label":"x","kind":"text"},{"key":"x","label":"y","kind":"text"}]""")]
    [InlineData("""[{"key":"x","label":"x","kind":"integer","min":9,"max":4}]""")]
    [InlineData("""[{"key":"x","label":"x","kind":"select","options":[]}]""")]
    [InlineData("""[{"key":"x","label":"x","kind":"text","span":12,"extra":true}]""")]
    public void UntrustedOrAmbiguousFormSchemasCannotBecomeApprovalInputs(string json) =>
        Assert.Throws<Fault>(() => new OaFormService(json));
}
