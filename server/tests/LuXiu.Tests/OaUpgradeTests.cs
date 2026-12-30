using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public void ApprovalSerialUpgradeCoversMultipleBatchesAndResumesAfterInstanceUpdates()
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>());
        store.InitializeTables();
        var at = new DateTime(2026, 12, 28, 1, 0, 0, DateTimeKind.Utc);
        var rows = Enumerable.Range(0, 205).Select(index =>
        {
            var id = 800000000000000L + index;
            return new OaInstance { Id = id, TenantId = index == 0 ? Store.Platform : 61 + index % 2, CreatedAt = at, UpdatedAt = at,
                SerialNo = $"OA-{id}", Version = 7, Status = "APPROVED" };
        }).ToArray();
        var messages = rows.Select(row => new Notification { Id = row.Id + 1000, TenantId = row.TenantId,
            CreatedAt = at, UpdatedAt = at, BusinessType = "OA_FINISHED", BusinessId = row.Id,
            Summary = row.SerialNo + " · O'Neil · 复核" }).ToArray();
        // 模拟审批单已更新而通知尚未更新的中断状态。
        rows[0].SerialNo = "OA-20261228-ABCDEFGH2345";
        store.Db.Insertable(rows).ExecuteCommand();
        store.Db.Insertable(messages).ExecuteCommand();
        var custom = store.Add(new OaInstance { Id = 17, SerialNo = "OA-17" });
        var unrelated = store.Add(new Notification { BusinessType = "OA_CC", Summary = messages[1].Summary });
        var otherType = store.Add(new Notification { BusinessType = "NOTICE_PUBLISH", Summary = messages[0].Summary });

        ReplayMigrationsFrom(store, "20261229_001");
        var actual = store.Rows<OaInstance>().ClearFilter().ToList().ToDictionary(row => row.Id);
        var summaries = store.Rows<Notification>().ClearFilter().ToList().ToDictionary(row => row.Id, row => row.Summary);
        Assert.Equal(rows[0].SerialNo, actual[rows[0].Id].SerialNo);
        Assert.Equal(custom.SerialNo, actual[custom.Id].SerialNo);
        Assert.Equal(unrelated.Summary, summaries[unrelated.Id]);
        Assert.Equal(otherType.Summary, summaries[otherType.Id]);
        Assert.All(rows, before =>
        {
            var after = actual[before.Id];
            Assert.Matches(@"^OA-20261228-[A-Z2-9]{12}$", after.SerialNo);
            Assert.Equal((before.TenantId, before.Version, before.Status, before.UpdatedAt),
                (after.TenantId, after.Version, after.Status, after.UpdatedAt));
            Assert.Equal(after.SerialNo + " · O'Neil · 复核", summaries[before.Id + 1000]);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ExistingApprovalSerialsAreReplacedOnceInListsDetailsMessagesAndPrint(int kind)
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        var team = await client.OaSetup(kind, print: true);
        var def = await client.PublishOa(team, OaTree(OaReview("check", [team.Owner])));
        var original = await client.StartOa(def);
        var id = long.Parse(Id(original));
        var task = await client.MyOaTask();
        var taskId = long.Parse(Id(task));
        var other = await client.StartOa(def, 95);
        using var scope = isolated.Services.CreateScope();
        var db = OaDatabase(scope, team);
        var store = db.Context;
        var physical = kind == 1 ? db.Main : store;
        var legacy = $"OA-{id}";
        var start = new DateTime(2026, 12, 26, 16, 0, 1, DateTimeKind.Utc);
        Assert.Equal(1, store.Db.Updateable<OaInstance>().SetColumns(i => i.SerialNo == legacy)
            .SetColumns(i => i.CreatedAt == start).Where(i => i.Id == id && i.TenantId == store.Owner).ExecuteCommand());
        var summary = legacy + " · Owner · check";
        Assert.Equal(1, store.Db.Updateable<Notification>().SetColumns(n => n.Summary == summary)
            .Where(n => n.TenantId == store.Owner && n.BusinessId == taskId).ExecuteCommand());

        // 从升级前的物理库账本启动。共享库上不能被平台租户过滤器挡住。
        ResetMigrationsFrom(physical, "20261229_001");
        var bootstrap = scope.ServiceProvider.GetRequiredService<Bootstrap>();
        bootstrap.Initialize();
        var path = $"{OaApps}/{id}";
        var instance = (await client.Call(path))["instance"]!;
        var serial = instance["serialNo"]!.GetValue<string>();
        Assert.Matches(@"^OA-20261227-[A-Z2-9]{12}$", serial);
        Assert.DoesNotContain(Id(original), serial);
        Assert.Equal(Rev(original), Rev(instance));
        Assert.Equal("RUNNING", instance["status"]!.ToString());
        foreach (var view in new[] { "MINE", "ALL" })
        {
            var page = await client.Call($"{OaApps}?scope={view}&keyword={serial}");
            var listed = Assert.Single(page["items"]!.AsArray())!;
            Assert.Equal(Id(original), Id(listed));
            Assert.Equal(serial, listed["serialNo"]!.ToString());
            Assert.Equal(0, Number(await client.Call($"{OaApps}?scope={view}&keyword={legacy}"), "total"));
        }
        var assigned = Assert.Single((await client.Call($"{OaTasks}?keyword={serial}"))["items"]!.AsArray())!;
        Assert.Equal(serial, assigned["instance"]!["serialNo"]!.ToString());
        var printed = await client.Call(path + "/print");
        Assert.Equal(serial, printed["printData"]!["process"]!["serialNo"]!.ToString());
        var inbox = (await client.Call("notifications?businessType=OA_APPROVAL"))["items"]!.AsArray();
        var message = Assert.Single(inbox, n => n!["businessId"]!.ToString() == Id(task))!;
        Assert.Equal(serial + " · Owner · check", message["summary"]!.ToString());
        Assert.Equal(other["serialNo"]!.ToString(), (await client.Call($"{OaApps}/{Id(other)}"))["instance"]!["serialNo"]!.ToString());
        ReplayMigrationsFrom(physical, "20261229_001");
        Assert.Equal(serial, (await client.Call(path))["instance"]!["serialNo"]!.ToString());
        Assert.Equal(0, SchemaMigrationRunner.For(physical).Run(physical));
        await client.OaVote(task);
        Assert.Equal("APPROVED", (await client.Call(path))["instance"]!["status"]!.ToString());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(420L)]
    public void OaUpgradePreservesPublishedFormsAndRunningInstancesInEachPhysicalStore(long tenantId)
    {
        using var store = TemporarySchemaStore(host.Services.GetRequiredService<ISchemaPlan>(), tenantId);
        store.InitializeTables();
        var definition = store.Add(new OaDefinition { Code = "v1", FormId = 801, PublishedVersion = 2 });
        var version = store.Add(new OaVersion { DefinitionId = definition.Id, VersionNo = 2,
            FormId = 801, FormVersion = 14, FormJson = OaSchema, NodesJson = "[]" });
        var instance = store.Add(new OaInstance { DefinitionId = definition.Id, ProcessVersionId = version.Id,
            FormId = 801, FormVersion = 14, Status = "RUNNING", DataJson = """{"amount":7}""", SerialNo = "OA-EXISTING" });
        var old = store.Add(new OaRecord { InstanceId = instance.Id, Action = "CC", TargetUserId = 71 });
        var sql = store.Db.Ado;
        if (tenantId == 0) sql.ExecuteCommand("UPDATE oa_process_def SET tenant_id = 621 WHERE code='v1'");
        foreach (var table in new[] { "def", "version", "instance" })
        {
            sql.ExecuteCommand($"ALTER TABLE oa_process_{table} DROP COLUMN binding_mode");
            if (host.UseMySql)
            {
                sql.ExecuteCommand($"ALTER TABLE oa_process_{table} MODIFY form_id BIGINT NOT NULL");
                if (table != "def") sql.ExecuteCommand($"ALTER TABLE oa_process_{table} MODIFY form_version INT NOT NULL");
            }
        }
        sql.ExecuteCommand("ALTER TABLE oa_process_task DROP COLUMN timeout_at");
        sql.ExecuteCommand("ALTER TABLE oa_process_record DROP COLUMN signature_file_id");
        sql.ExecuteCommand("ALTER TABLE oa_process_cc DROP COLUMN recipient_name");
        sql.ExecuteCommand("DROP TABLE oa_process_comment");
        sql.ExecuteCommand("DROP TABLE oa_process_delivery");
        ReplayMigrationsFrom(store, "20261226_002");
        Assert.Equal(0, SchemaMigrationRunner.For(store).Run(store));
        Assert.Equal("FORM_SCHEMA", sql.GetString("SELECT binding_mode FROM oa_process_def WHERE code='v1'"));
        Assert.Equal("FORM_SCHEMA", store.Get<OaVersion>(version.Id).BindingMode);
        Assert.Equal(OaSchema, store.Get<OaVersion>(version.Id).FormJson);
        Assert.True(store.Db.DbMaintenance.IsAnyColumn("oa_process_cc", "recipient_name", false));
        Assert.True(store.Db.DbMaintenance.IsAnyColumn("oa_process_task", "timeout_at", false));
        var app = store.Get<OaInstance>(instance.Id);
        Assert.Equal("OA-EXISTING", app.SerialNo);
        Assert.Equal(("FORM_SCHEMA", 14, 801L, "RUNNING", instance.DataJson),
            (app.BindingMode, app.FormVersion, app.FormId, app.Status, app.DataJson));
        Assert.Equal(71L, store.Get<OaRecord>(old.Id).TargetUserId);
        Assert.Null(store.Get<OaRecord>(old.Id).SignatureFileId);
        Assert.Empty(store.Rows<OaComment>().ToList());
        Assert.Empty(store.Rows<OaDelivery>().ToList());
        store.Add(new OaDefinition { Code = "custom", BindingMode = "CUSTOM_ROUTE" });
        store.Add(new OaVersion { DefinitionId = definition.Id, VersionNo = 3, BindingMode = "CUSTOM_ROUTE" });
        store.Add(new OaInstance { SerialNo = "OA-NEW", BindingMode = "CUSTOM_ROUTE" });
    }
}
