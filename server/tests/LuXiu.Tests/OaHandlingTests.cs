using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task OaClaimReservesPoolForExactlyOneSignerAndUnclaimReleasesIt()
    {
        var team = await OaSetup();
        var node = ExtendOa(OaReview("handle", [team.A, team.B], "OR"),
            new { candidatePool = true, allowedActions = new[] { "APPROVE", "CLAIM", "UNCLAIM" } });
        var def = await PublishOa(team, OaTree(node));
        var app = await StartOa(def);
        await SwitchOa(team, "reviewb");
        var b = await MyOaTask();
        await SwitchOa(team, "reviewa");
        var a = await MyOaTask();
        Assert.Equal("OPEN", a["claimState"]!.ToString());
        Assert.Equal("OA_CLAIM_INVALID", (await OaVote(a, status: 409))["code"]!.ToString());
        await OaVote(a, "claim");
        await OaVote(a, "claim", 409);
        var claimed = await MyOaTask();
        Assert.Equal("CLAIMED", claimed["claimState"]!.ToString());
        Assert.NotNull(claimed["claimedAt"]);
        Assert.Equal("OA_ACTION_DISABLED", (await OaVote(claimed, "reject", 403))["code"]!.ToString());
        await SwitchOa(team, "reviewb");
        Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
        await OaVote(b, "claim", 409);
        await SwitchOa(team, "reviewa");
        await OaVote(claimed, "unclaim");
        await SwitchOa(team, "reviewb");
        var available = await MyOaTask();
        Assert.Equal("OPEN", available["claimState"]!.ToString());
        await OaVote(available, "claim");
        Assert.Equal("APPROVED", (await OaVote(await MyOaTask()))["status"]!.ToString());
        var records = OaKeys((await Call(OaApps + "/" + Id(app)))["records"]!, "action");
        Assert.Equal(2, records.Count(a => a == "CLAIM"));
        Assert.Contains("UNCLAIM", records);
        await SwitchOa(team, "reviewa");
        Assert.Equal(0, Number(await Call(OaTasks + "?state=PENDING"), "total"));
    }

    [Fact]
    public async Task OaBatchSkipsMissingInputAndSignatureAndReportsPerTaskFailure()
    {
        var team = await OaSetup();
        var normal = await PublishOa(team, OaTree(OaReview("pass", [team.Owner])), "normal");
        var signature = await PublishOa(team, OaTree(ExtendOa(OaReview("sign", [team.Owner]),
            new { signatureRequired = true })), "signature");
        var schema = OaSchema.Replace("\"label\":\"说明\"", "\"label\":\"说明\",\"required\":true");
        var form = await Call("form-schemas", new { code = "required", name = "补填", status = 1, schemaJson = schema }, 201);
        await Call($"form-schemas/{Id(form)}/publish", method: "POST");
        var nodes = OaTree(OaReview("edit", [team.Owner], note: "EDIT"));
        nodes[0] = ExtendOa(nodes[0], new { fieldPermissions = new
            { amount = "EDIT", category = "EDIT", note = "READONLY", privateText = "EDIT" } });
        var fill = await PublishOa(team with { FormId = Id(form) }, nodes, "fill");
        await StartOa(normal);
        await StartOa(signature);
        await Call(OaApps, new { title = "补填", processVersion = 1, definitionId = fill, data = new { amount = 1 } }, 201);
        async Task<object> Item(string key)
        {
            var task = await MyOaTask(key: key);
            return new { taskId = Id(task), version = Rev(task) };
        }
        var success = await Item("pass");
        var path = OaTasks + "/batch-approve";
        await Call(path, new { items = new[] { success, success } }, 400);
        var items = new[] { success, await Item("sign"), await Item("edit"), new { taskId = "1", version = 1 } };
        var result = await Call(path, new { items, comment = "批量办理" });
        Assert.Equal(["APPROVED", "SKIPPED", "SKIPPED", "FAILED"], OaKeys(result, "status"));
        Assert.Equal("OA_SIGNATURE_REQUIRED", result[1]!["errorCode"]!.ToString());
        Assert.Equal("OA_FIELD_INVALID", result[2]!["errorCode"]!.ToString());
        Assert.Equal(2, Number(await Call(OaTasks + "?state=PENDING"), "total"));
    }

    private async Task<string> UploadOa(JsonNode task, string filename, byte[] bytes, string type)
    {
        using var form = new MultipartFormDataContent();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new(type);
        form.Add(content, "file", filename);
        using var result = await api.PostAsync($"{OaTasks}/{Id(task)}/evidence", form);
        var node = JsonNode.Parse(await result.Content.ReadAsStringAsync())!;
        Assert.True(result.IsSuccessStatusCode, node["code"]?.ToString());
        return Id(node["data"]!);
    }

    [Fact]
    public async Task OaEvidenceBelongsToSignerTaskAndVisiblePrintDataOnly()
    {
        var team = await OaSetup(print: true);
        var def = await PublishOa(team, OaTree(ExtendOa(OaReview("line", [team.A]), new { signatureRequired = true })));
        var sources = (await Call("print-templates/bindings")).AsArray();
        var fields = Assert.Single(sources, s => s!["definitionId"]?.ToString() == def)!["fields"]!;
        var keys = OaKeys(fields, "key");
        Assert.Contains("records.signature", keys);
        Assert.Contains("process.serialNo", keys);
        Assert.Contains("form.amount", keys);
        Assert.DoesNotContain("form.privateText", keys);
        var app = await StartOa(def);
        var other = await StartOa(def);
        await SwitchOa(team, "reviewa");
        var task = await MyOaTask(Id(app));
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var signature = await UploadOa(task, "signature.png", png, "image/png");
        var attachment = await UploadOa(task, "proof.txt", "proof"u8.ToArray(), "text/plain");
        var truncated = await UploadOa(task, "incomplete.png", png[..16], "image/png");
        var unrelated = await UploadOa(await MyOaTask(Id(other)), "wrong.png", png, "image/png");
        var path = $"{OaApps}/{Id(app)}";
        var approve = $"{OaTasks}/{Id(task)}/approve";
        Assert.Equal("OA_SIGNATURE_REQUIRED", (await OaVote(task, status: 400))["code"]!.ToString());
        await Call(approve, new { version = Rev(task), signatureFileId = unrelated }, 400);
        await Call(approve, new { version = Rev(task), signatureFileId = truncated }, 400);
        await Call(approve, new { version = Rev(task), signatureFileId = attachment }, 400);
        await Call(approve, new { version = Rev(task), signatureFileId = signature, attachmentIds = new[] { unrelated } }, 400);
        await Call(approve, new { version = Rev(task), signatureFileId = signature, attachmentIds = new[] { attachment } });
        var data = (await Call(path + "/print"))["printData"]!;
        Assert.DoesNotContain("confidential-content", data.ToJsonString());
        Assert.Null(data["form"]!["privateText"]);
        Assert.Equal("一", data["form"]!["category"]!.ToString());
        var record = Assert.Single(data["records"]!.AsArray(), r => r!["signature"] != null)!;
        Assert.Equal("proof.txt", record["attachments"]!.ToString());
        Assert.Equal("data:image/png;base64," + Convert.ToBase64String(png), record["signature"]!.ToString());
        await SwitchOa(team, "owner");
        Assert.Equal(png, await api.GetByteArrayAsync(path + "/evidence/" + signature));
        await Call(path + "/evidence/" + unrelated, status: 404);
        await SwitchOa(team, "reviewb");
        await Call(path + "/evidence/" + signature, status: 403);
        await OaSetup(2);
        await Call(path + "/evidence/" + signature, status: 404);
    }
}
