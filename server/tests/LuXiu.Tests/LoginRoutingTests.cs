using System.Text.Json.Nodes;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task BootstrapRebuildsRoutingAndAddsTotpColumnsToExistingUserTables()
    {
        using var isolated = new Host();
        var root = new ApiTests(isolated);
        using var client = root.api;
        await root.Login();
        var shared = await root.CreateTenant(1, isolated.Password);
        var otherPassword = Guid.NewGuid().ToString("N") + "!a1";
        var dedicated = await root.CreateTenant(2, otherPassword);
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var stores = new[] { db.Main, db.For(long.Parse(Id(dedicated))) };
        // 仅在夹具创建的两份隔离库内模拟升级前的结构，保留现有用户和密码。
        db.Main.Db.Ado.ExecuteCommand("DROP TABLE sys_account_directory");
        foreach (var store in stores)
        {
            store.Db.Ado.ExecuteCommand("ALTER TABLE sys_user DROP COLUMN totp_enabled");
            store.Db.Ado.ExecuteCommand("ALTER TABLE sys_user DROP COLUMN encrypted_totp_secret");
            store.Db.Ado.ExecuteCommand("ALTER TABLE sys_user DROP COLUMN totp_last_step");
        }
        scope.ServiceProvider.GetRequiredService<Bootstrap>().Initialize();
        Assert.Equal(3, db.Main.Rows<AccountDirectory>().Count());
        Assert.False(stores[1].Db.DbMaintenance.IsAnyTable("sys_account_directory", false));
        await root.Login();
        foreach (var (company, password) in new[] { (shared, isolated.Password), (dedicated, otherPassword) })
        {
            var login = await root.Call("auth/login", new { account = "owner", password });
            Assert.Equal(Id(company), login["user"]!["tenantId"]!.ToString());
            root.Token(login);
            Assert.False((await root.Call("account/totp"))["enabled"]!.GetValue<bool>());
        }
    }

    [Fact]
    public async Task HostAndCompanyCanShareCredentialsWithoutOpeningUnrelatedTenantDatabases()
    {
        using var isolated = new Host();
        var root = new ApiTests(isolated);
        var guest = new ApiTests(isolated);
        using var admin = root.api;
        using var client = guest.api;
        await root.Login();
        var shared = await root.CreateTenant(1, isolated.Password);
        var unrelated = await root.CreateTenant(2, isolated.Password);
        var tenantId = Id(shared);
        var body = new { account = isolated.SuperAccount, password = isolated.Password };
        var wrong = await guest.Call("auth/login", new { body.account, password = "wrong" }, 401);
        var absent = await guest.Call("auth/login", new { account = "nobody", password = "wrong" }, 401);
        foreach (var key in new[] { "code", "message", "details" })
            Assert.True(JsonNode.DeepEquals(absent[key], wrong[key]), key);
        await root.Switch(tenantId);
        await root.Call("users", new { body.account, realName = "财务", initialPassword = body.password,
            posId = await root.CreatePosition(), employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, status = 1 }, 201);
        await root.Switch("0");
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var directory = scope.ServiceProvider.GetRequiredService<AccountDirectoryService>();
        var dedicated = db.For(long.Parse(Id(unrelated)));
        var statements = 0;
        dedicated.Db.Aop.OnLogExecuting = (_, _) => statements++;
        Assert.Equal(2, directory.Candidates(body.account, null).Count());
        Assert.Empty(directory.Candidates("missing@example.org", null));
        Assert.Null(directory.Recovery("owner", null, null));
        Assert.Equal(0, statements);
        Assert.Equal(2, directory.Candidates("owner", null).Count());
        Assert.True(statements > 0);

        var selection = await guest.Call("auth/login", body);
        var choices = selection["tenantChoices"]!.AsArray();
        Assert.Equal(new[] { "0", tenantId }, choices.Select(x => x!["tenantId"]!.ToString()));
        var selectionToken = selection["selectionToken"]!.ToString();
        var hostLogin = await guest.Call("auth/login/select-tenant", new { tenantId = "0", selectionToken });
        Assert.True(hostLogin["user"]!["isSuperAdmin"]!.GetValue<bool>());
        var another = await guest.Call("auth/login", body);
        var statusPath = "tenants/" + tenantId + "/status";
        await root.Call(statusPath, new { status = 2, version = 0 }, method: "PUT");
        await root.Call(statusPath, new { status = 1, version = 1 }, method: "PUT");
        await guest.Call("auth/login/select-tenant", new { tenantId, selectionToken = another["selectionToken"]!.ToString() }, 401);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DirectoryFollowsUserWritesBatchImportAndTenantLifecycle(int kind)
    {
        using var isolated = new Host();
        var root = new ApiTests(isolated);
        var member = new ApiTests(isolated);
        using var admin = root.api;
        using var client = member.api;
        await root.Login();
        var tenant = await root.CreateTenant(kind, isolated.Password);
        var owner = long.Parse(Id(tenant));
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        List<AccountDirectory> Routes() => db.Main.Rows<AccountDirectory>().Where(x => x.TenantId == owner).ToList();
        Assert.Equal("owner", Assert.Single(Routes()).Account);
        member.Token(await member.Call("auth/login", new { account = "owner", password = isolated.Password }));
        var posId = await member.CreatePosition("ENG");
        var create = new { account = "Ledger", realName = "财务主管", email = "Finance@Example.org", phone = "13800000001",
            employeeStatus = "ACTIVE", employmentType = "FULL_TIME", status = 1, sortNo = 0, posId, initialPassword = isolated.Password };
        var employee = await member.Call("users", create, 201);
        var userId = long.Parse(Id(employee));
        var userPath = "users/" + userId;
        AccountDirectory Route() => Routes().Single(x => x.UserId == userId);
        var first = Route();
        Assert.Equal(("ledger", "finance@example.org", create.phone), (first.Account, first.Email, first.Phone));
        var login = await member.Call("auth/login", new { account = " FINANCE@example.org ", password = isolated.Password });
        Assert.Equal(Id(employee), login["user"]!["userId"]!.ToString());

        var physical = db.For(owner);
        Assert.Throws<InvalidOperationException>(() => physical.Atomic<bool>(() =>
        {
            var row = physical.Get<User>(userId);
            row.Email = "uncommitted@example.org";
            physical.Save(row, row.Version);
            throw new InvalidOperationException("Rollback");
        }));
        Assert.Equal(first.Email, Route().Email);
        var changed = await member.Call(userPath, new { account = "Finance", create.realName, email = "Books@Example.org",
            phone = "13800000002", create.employeeStatus, create.employmentType, create.status, create.sortNo, posId,
            version = Number(employee, "version") }, method: "PUT");
        var next = Route();
        Assert.Equal(first.Id, next.Id);
        Assert.Equal(("finance", "books@example.org", "13800000002"), (next.Account, next.Email, next.Phone));
        await member.Call("auth/login", new { account = first.Email, password = isolated.Password }, 401);
        await member.Call(userPath + "/status", new { status = 2, version = Number(changed, "version") }, method: "PUT");
        Assert.Single(Routes());
        await member.Call("auth/login", new { account = next.Account, password = isolated.Password }, 401);
        await member.Call(userPath + "/status", new { status = 1, version = physical.Get<User>(userId).Version }, method: "PUT");
        Assert.Equal(next.Email, Route().Email);
        var preview = await member.Csv("users", "Finance,主管,,ENG,13800000003,cost@example.org,ACTIVE,FULL_TIME,1,0\r\n" +
            "Analyst,分析专员,,ENG,13800000004,data@example.org,ACTIVE,FULL_TIME,1,0\r\n");
        await member.Call("org-imports/commit", new { mode = "UPSERT", skipErrors = false,
            importToken = preview["importToken"]!.ToString() });
        Assert.Equal("cost@example.org", Route().Email);
        Assert.Equal("data@example.org", Routes().Single(x => x.Account == "analyst").Email);
        await member.Call(userPath, method: "DELETE");
        Assert.DoesNotContain(Routes(), x => x.UserId == userId);
        var path = "tenants/" + owner;
        await root.Call(path + "/status", new { status = 2, version = 0 }, method: "PUT");
        Assert.Empty(Routes());
        await member.Call("auth/login", new { account = "owner", password = isolated.Password }, 401);
        await root.Call(path + "/status", new { status = 1, version = 1 }, method: "PUT");
        Assert.Equal(new[] { "analyst", "owner" }, Routes().Select(x => x.Account).Order());
        await member.Call("auth/login", new { account = "owner", password = isolated.Password });
        await root.Call(path, method: "DELETE");
        Assert.Empty(Routes());
        await member.Call("auth/login", new { account = "owner", password = isolated.Password }, 401);
    }

    [Fact]
    public async Task SelectionIsLimitedToVerifiedCompaniesBoundToTheClientAndConsumedOnce()
    {
        var clock = new TestClock();
        using var isolated = new Host { TestServices = services => services.AddSingleton<TimeProvider>(clock) };
        var root = new ApiTests(isolated);
        var guest = new ApiTests(isolated);
        using var admin = root.api;
        using var client = guest.api;
        await root.Login();
        var shared = await root.CreateTenant(1, isolated.Password);
        var separate = await root.CreateTenant(2, isolated.Password);
        var unrelated = await root.CreateTenant(1, Guid.NewGuid().ToString("N") + "!a1");
        var body = new { account = "owner", password = isolated.Password };
        const string select = "auth/login/select-tenant";
        async Task<string> Challenge()
        {
            var pending = await guest.Call("auth/login", body);
            Assert.True(pending["requiresTenantSelection"]!.GetValue<bool>());
            Assert.False(pending["requiresTwoFactor"]!.GetValue<bool>());
            Assert.Null(pending["accessToken"]);
            Assert.Null(pending["refreshToken"]);
            Assert.Null(pending["user"]);
            var choices = pending["tenantChoices"]!.AsArray();
            Assert.Equal(2, choices.Count);
            foreach (var expected in new[] { shared, separate })
            {
                var choice = choices.Single(x => x!["tenantId"]!.ToString() == Id(expected))!;
                Assert.Equal(new[] { "code", "name", "tenantId" }, choice.AsObject().Select(x => x.Key).Order());
                Assert.Equal(expected["code"]!.ToString(), choice["code"]!.ToString());
                Assert.Equal(expected["name"]!.ToString(), choice["name"]!.ToString());
            }
            Assert.DoesNotContain(unrelated["code"]!.ToString(), pending.ToJsonString());
            return pending["selectionToken"]!.GetValue<string>();
        }

        var selectionToken = await Challenge();
        using var scope = isolated.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessions>();
        Assert.Single(sessions.Online());
        Assert.Null(db.For(long.Parse(Id(shared))).Rows<User>().Single().LastLoginAt);
        Assert.Equal(0, db.For(long.Parse(Id(unrelated))).Rows<User>().Single().FailedLoginCount);
        await guest.Call(select, new { selectionToken, tenantId = Id(unrelated) }, 401);
        await guest.Call(select, new { selectionToken, tenantId = Id(shared) }, 401);
        selectionToken = await Challenge();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OtherDevice/1");
        await guest.Call(select, new { selectionToken, tenantId = Id(shared) }, 401);
        client.DefaultRequestHeaders.UserAgent.Clear();
        selectionToken = await Challenge();
        client.DefaultRequestHeaders.Host = shared["host"]!.ToString();
        await guest.Call(select, new { selectionToken, tenantId = Id(separate) }, 401);
        client.DefaultRequestHeaders.Host = null;
        selectionToken = await Challenge();
        clock.Offset = TimeSpan.FromSeconds(121);
        await guest.Call(select, new { selectionToken, tenantId = Id(shared) }, 401);
        clock.Offset = TimeSpan.Zero;
        selectionToken = await Challenge();
        await guest.Call(select, new { selectionToken }, 400);
        var second = new { selectionToken, tenantId = Id(separate) };
        var login = await guest.Call(select, second);
        await guest.Call(select, second, 401);
        Assert.Equal(Id(separate), login["user"]!["tenantId"]!.ToString());
        guest.Token(login);
        Assert.Equal(Id(separate), (await guest.Call("auth/me"))["tenantId"]!.ToString());
        var destination = db.For(long.Parse(Id(separate)));
        var owner = destination.Rows<User>().Single();
        Assert.NotNull(owner.LastLoginAt);
        Assert.Single(sessions.Online(destination.Owner));
        Assert.Single(destination.Rows<AuditLog>().Where(a => a.LogType == "LOGIN" && a.OperatorId == owner.Id
            && a.Action == "LOGIN" && a.StatusCode == 200).ToList());
    }

    [Fact]
    public async Task PasswordRoutesDirectlyToTheOnlyMatchingCompanyWithoutListingTenants()
    {
        using var isolated = new Host();
        var root = new ApiTests(isolated);
        var guest = new ApiTests(isolated);
        using var admin = root.api;
        using var client = guest.api;
        await root.Login();
        var other = Guid.NewGuid().ToString("N") + "!a1";
        var shared = await root.CreateTenant(1, isolated.Password);
        var dedicated = await root.CreateTenant(2, other);
        foreach (var (tenant, password) in new[] { (shared, isolated.Password), (dedicated, other) })
        {
            var login = await guest.Call("auth/login", new { account = "  OwNeR ", password });
            Assert.Equal(Id(tenant), login["user"]!["tenantId"]!.ToString());
            Assert.False(login["requiresTenantSelection"]!.GetValue<bool>());
            Assert.False(login["requiresTwoFactor"]!.GetValue<bool>());
            Assert.Null(login["tenantChoices"]);
            Assert.NotEmpty(login["accessToken"]!.ToString());
            guest.Token(login);
            Assert.Equal(Id(tenant), (await guest.Call("auth/me"))["tenantId"]!.ToString());
        }
        client.DefaultRequestHeaders.Authorization = null;
        foreach (var account in new[] { "unknown", "owner" })
        {
            var denied = await guest.Call("auth/login", new { account, password = "incorrect" }, 401);
            Assert.Equal(ErrorCodes.LoginFailed, denied["code"]!.ToString());
            Assert.DoesNotContain(Id(shared), denied.ToJsonString());
            Assert.DoesNotContain(Id(dedicated), denied.ToJsonString());
        }
        await guest.AssertNoPublicTenants();
        var brand = await guest.Call("auth/tenant-branding?tenantCode=" + dedicated["code"]);
        Assert.Equal("0", brand["tenantId"]!.ToString());
        Assert.False(brand.AsObject().ContainsKey("tenants"));
        Assert.False(brand.AsObject().ContainsKey("allowTenantSelect"));
    }
}
