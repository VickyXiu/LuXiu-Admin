using LuXiu.Core;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task TenantCreationRequiresNamedAdministratorAndExplicitGrant()
    {
        await Login();
        var code = "strict" + Guid.NewGuid().ToString("N")[..10];
        var menus = Flatten(await Call("tenant-packages/grantable-menus")).Select(Id).ToArray();
        var request = new { code, name = "Strict", tenantType = 1, status = 1, adminAccount = "owner",
            adminRealName = "Owner", grantedMenuIds = menus };
        await Call("tenants", request with { adminRealName = " " }, 400);
        await Call("tenants", request with { tenantType = 2 }, 400);
        await Call("tenants", request with { grantedMenuIds = [] }, 400);
        await Call("tenants", new { code, name = "Strict", tenantType = 1, status = 1, adminAccount = "owner", adminRealName = "Owner" }, 400);
        var basics = FeaturePolicy.Limit([new() { Code = "home", Id = 1 }, new() { Code = "account", Id = 2 },
            new() { Code = "messages", Id = 3 }, new() { Code = "user", Id = 4 }], null);
        Assert.Equal(["home", "account", "messages"], basics.Select(m => m.Code));
    }

    [Fact]
    public async Task MissingBusinessFieldsNeverImplicitlyEnableOrBroadcast()
    {
        await NewOwner();
        await Call("orgs", new { code = "missing", name = "Organization", status = 1, sortNo = 0, parentId = 0 }, 400);
        await Call("orgs", new { code = "missing", name = "Organization", status = 1, orgType = "201", parentId = 0 }, 400);
        await Call("orgs", new { code = "missing", name = "Organization", status = 1, orgType = "201", sortNo = 0 }, 400);
        await Call("positions", new { code = "job", name = "Job", status = 1 }, 400);
        await Call("roles", new { code = "chief", name = "Chief", status = 1, sortNo = 0 }, 400);
        await Call("users", new { account = "strict", realName = "Strict", status = 1 }, 400);
        await Call("notices", new { title = "Test", content = "Text", noticeType = "ADMIN", priority = "NORMAL" }, 400);
        await Call("notification-rules/NOTICE_APPROVAL", new { enabled = true, inboxEnabled = true,
            emailEnabled = false, webhookEnabled = false, workdayStartHour = 8, workdayEndHour = 18,
            timeZoneId = "Asia/Shanghai", reminderIntervalMinutes = 60, dailyReminderLimit = 2 }, 400, "PUT");
        var position = Id(await Call("positions", new { code = "job", name = "Job", status = 1, sortNo = 0 }, 201));
        var user = await Call("users", new { account = "strict", realName = "Strict", status = 1,
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = position }, 201);
        var path = "users/" + Id(user);
        var disabled = Id(await Call("positions", new { code = "inactive", name = "Inactive", status = 2, sortNo = 0 }, 201));
        var input = new { account = "another", realName = "Another", status = 1, employeeStatus = "ACTIVE",
            employmentType = "FULL_TIME", sortNo = 0, posIds = new[] { position }, version = Number(user, "version") };
        await Call("users", input, 400);
        await Call(path, input with { account = "strict" }, 400, "PUT");
        foreach (var posId in new object?[] { null, 0, disabled, "999999" })
        {
            var invalid = new { input.account, input.realName, input.status, input.employeeStatus,
                input.employmentType, input.sortNo, input.posIds, input.version, posId };
            await Call("users", invalid, 400);
            await Call(path, invalid with { account = "strict" }, 400, "PUT");
        }
        var saved = await Call(path);
        Assert.Null(saved["gender"]);
        Assert.Equal(position, saved["posId"]!.ToString());
        Assert.Equal("Strict", saved["realName"]!.ToString());
        Assert.Equal(position, Assert.Single(saved["posIds"]!.AsArray())!.ToString());

        await NewOwner();
        await Call("users", new { input.account, input.realName, input.status, input.employeeStatus,
            input.employmentType, input.sortNo, posId = position }, 400);
    }

    [Fact]
    public async Task ImportModeMustBeExplicitAndMatchPreviewBeforeConsumption()
    {
        await NewOwner();
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("orgs"), "kind");
        form.Add(new ByteArrayContent(await api.GetByteArrayAsync("org-imports/template?kind=orgs")), "file", "orgs.csv");
        using var result = await api.PostAsync("org-imports/preview", form);
        Assert.Equal(400, (int)result.StatusCode);
        var preview = await Csv("orgs", "BR,Branch,,201,0,,1\r\n");
        var importToken = preview["importToken"]!.ToString();
        await Call("org-imports/commit", new { importToken, skipErrors = false }, 400);
        foreach (string mode in new[] { "", "INVALID", "CREATE_ONLY" })
            await Call("org-imports/commit", new { importToken, mode, skipErrors = false }, 400);
        await Call("org-imports/commit", new { importToken, mode = "UPSERT", skipErrors = false });
    }
}
