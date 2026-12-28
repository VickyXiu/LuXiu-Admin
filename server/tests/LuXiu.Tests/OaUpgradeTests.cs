using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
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
