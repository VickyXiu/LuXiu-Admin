using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using LuXiu.Application;
using LuXiu.Core;
using Xunit;

public sealed class OaRulesTests
{
    [Theory]
    [InlineData("https://hooks.example.org/events", true)]
    [InlineData("http://hooks.example.org/events", false)]
    [InlineData("https://localhost/api", false)]
    [InlineData("https://a.localhost./api", false)]
    [InlineData("https://127.0.0.1/api", false)]
    [InlineData("https://[::1]/api", false)]
    [InlineData("https://[::ffff:127.0.0.1]/api", false)]
    [InlineData("https://10.0.0.2/api", false)]
    [InlineData("https://169.254.169.254/", false)]
    [InlineData("https://internal/api", false)]
    [InlineData("https://user@hooks.example.org/events", false)]
    [InlineData("https://hooks.example.org/#fragment", false)]
    [InlineData("https://hooks.example.org/?query=field", false)]
    [InlineData("https://hooks.example.org/\r\n", false)]
    public void CallbacksRequireAnUnambiguousPublicHttpsAddress(string url, bool allowed) =>
        Assert.Equal(allowed, OaWebhookService.ValidUrl(url));

    [Theory]
    [InlineData("[11,\"11\"]")]
    [InlineData("[0]")]
    [InlineData("[-1]")]
    [InlineData("[true]")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("[\" 11\"]")]
    [InlineData("1.5")]
    public void FormPeopleRejectInvalidIdsAndDuplicateUsersRegardlessOfRepresentation(string json)
    {
        var value = JsonSerializer.Deserialize<JsonElement>(json);
        var fault = Assert.Throws<Fault>(() => OaFormService.UserIds(value));
        Assert.Equal(ErrorCodes.OaAssigneeInvalid, fault.Code);
    }

    [Theory]
    [InlineData("INCLUSIVE", 90, "2,0")]
    [InlineData("INCLUSIVE", 0, "1")]
    [InlineData("CONDITION", 90, "2")]
    [InlineData("CONDITION", 0, "1")]
    public void PriorityIsNotTheLaneIndexAndFallbackDoesNotParticipateInAnInclusiveJoin(string kind, int amount, string indexes)
    {
        OaBranch[] branches =
        [
            new(5, [new("FIELD", "amount", "GE", "20", null)], []),
            new(8, [], []),
            new(1, [new("FIELD", "amount", "GT", "50", null)], [])
        ];
        var node = new OaNodeInput("g", "Gateway", kind, null, null, null, null, null, branches);
        var services = new ServiceCollection().AddLogging();
        services.AddOaWorkflows();
        using var host = services.BuildServiceProvider();
        using var scope = host.CreateScope();
        List<int> selected = [];
        var gate = OaGatewayService.Build(node, new() { ["amount"] = JsonSerializer.SerializeToElement(amount) },
            new(), index => new Capture(index, selected) { Id = $"lane:{index}" });
        scope.ServiceProvider.GetRequiredService<OaWorkflowService>().Run(0, new OaInstance { ProcessVersion = 1 }, gate);
        Assert.Equal(indexes, string.Join(',', selected));
    }

    private sealed class Capture(int index, List<int> selected) : Elsa.Workflows.CodeActivity
    {
        protected override void Execute(Elsa.Workflows.ActivityExecutionContext context) => selected.Add(index);
    }
}
