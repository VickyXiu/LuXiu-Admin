using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AccountDirectoryFieldsAreScopedValidatedAndClearable(int kind)
    {
        await NewOwner();
        var foreign = Id(await Call("users", new { account = "outside", realName = "Other", posId = await CreatePosition(),
            sortNo = 0, status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME" }, 201));
        await NewOwner(kind);
        var posId = await CreatePosition("ENG");
        var basic = new { account = "chief", realName = "Manager", posId, sortNo = 0, status = 1,
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME" };
        var manager = Id(await Call("users", basic, 201));
        var disabled = Id(await Call("users", basic with { account = "inactive", status = 2 }, 201));
        var deleted = Id(await Call("users", basic with { account = "removed" }, 201));
        await Call("users/" + deleted, method: "DELETE");
        await Call("languages", new { code = "fr-FR", name = "French", weekStart = 1, direction = "LTR",
            active = false, isDefault = false }, 201);
        var missing = new { account = "reader", realName = "Member", posId, basic.status, basic.employeeStatus, basic.employmentType };
        await Call("users", missing, 400);
        var input = new { missing.account, missing.realName, posId, basic.status, basic.employeeStatus, basic.employmentType,
            jobNum = "  AX-100  ", managerUserId = (string?)manager, joinDate = (string?)"2024-02-29",
            sortNo = 12, remark = "  Notes  ", languageCode = "en-US", version = 0 };
        foreach (var bad in new[] { disabled, deleted, foreign, "0", "1234" })
            await Call("users", input with { managerUserId = bad }, 400);
        await Call("users", input with { languageCode = "fr-FR" }, 400);
        await Call("users", input with { languageCode = "unknown" }, 400);
        await Call("users", input with { joinDate = "2023-02-29" }, 400);
        await Call("users", input with { jobNum = new string('X', 33) }, 400);
        await Call("users", input with { remark = new string('X', 501) }, 400);

        var created = await Call("users", input, 201);
        var id = Id(created);
        var path = "users/" + id;
        var match = Assert.Single((await Call("users?keyword=AX-1"))["items"]!.AsArray())!;
        foreach (var item in new[] { created, match, await Call(path) })
        {
            Assert.Equal(id, Id(item));
            Assert.Equal("AX-100", item["jobNum"]!.ToString());
            Assert.Equal(manager, item["managerUserId"]!.ToString());
            Assert.Equal("Manager", item["managerName"]!.ToString());
            Assert.Equal("2024-02-29", item["joinDate"]!.ToString());
            Assert.Equal(12, Number(item, "sortNo"));
            Assert.Equal("Notes", item["remark"]!.ToString());
            Assert.Equal("en-US", item["languageCode"]!.ToString());
        }
        var next = Id(await Call("users", input with { account = "second", jobNum = "AX-200" }, 201));
        var first = Id(await Call("users", input with { account = "first", jobNum = "AX-300", sortNo = 1 }, 201));
        var ordered = (await Call("users?keyword=AX-"))["items"]!.AsArray();
        Assert.Equal(new[] { first, id, next }, ordered.Select(item => Id(item!)));
        await Call(path, missing, 400, "PUT");
        await Call(path, input with { managerUserId = id }, 400, "PUT");
        await Call(path, input with { managerUserId = null, joinDate = null, jobNum = " ", sortNo = 0,
            remark = "", languageCode = " ", version = Number(created, "version") }, method: "PUT");
        var saved = await Call(path);
        foreach (var field in new[] { "managerUserId", "managerName", "joinDate", "languageCode" })
            Assert.Null(saved[field]);
        Assert.Equal("", saved["jobNum"]!.ToString());
        Assert.Equal("", saved["remark"]!.ToString());
        Assert.Equal(0, Number(saved, "sortNo"));
    }

    [Fact]
    public async Task AccountDirectoryImportRequiresSortAndKeepsFieldsOutsideTemplate()
    {
        await NewOwner();
        var posId = await CreatePosition("ENG");
        var user = await Call("users", new { account = "reader", realName = "Reader", posId, employeeStatus = "ACTIVE",
            employmentType = "FULL_TIME", status = 1, sortNo = 2, jobNum = "X9", remark = "Keep",
            joinDate = "2024-02-29", languageCode = "en-US" }, 201);
        var preview = await Csv("users", "reader,Reader,,ENG,,,ACTIVE,FULL_TIME,1,9\r\n" +
            "invalid,Invalid,,ENG,,,ACTIVE,FULL_TIME,1,\r\n");
        Assert.Equal(1, Number(preview["summary"]!, "errorCount"));
        Assert.Equal(1, Number(preview["summary"]!, "updateCount"));
        Assert.Contains("sortNo", preview["rows"]![1]!["reason"]!.ToString());
        await Call("org-imports/commit", new { mode = "UPSERT", skipErrors = true, importToken = preview["importToken"]!.ToString() });
        var saved = await Call("users/" + Id(user));
        Assert.Equal(9, Number(saved, "sortNo"));
        Assert.Equal("X9", saved["jobNum"]!.ToString());
        Assert.Equal("Keep", saved["remark"]!.ToString());
        Assert.Equal("2024-02-29", saved["joinDate"]!.ToString());
        Assert.Equal("en-US", saved["languageCode"]!.ToString());
    }
}
