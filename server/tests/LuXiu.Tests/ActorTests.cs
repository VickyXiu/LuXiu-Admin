using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ActorTypeComesFromTheExecutionContext(int isolation)
    {
        await Login();
        var created = await CreateTenant(isolation);
        Assert.Equal("USER", created["createdByType"]!.ToString());
        await Switch(Id(created));
        var org = await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "RD", name = "研发部",
            createdByType = "SYSTEM", updatedByType = "OPEN_API" }, 201);
        Assert.Equal("USER", org["createdByType"]!.ToString());
        Assert.Equal("USER", org["updatedByType"]!.ToString());

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var tenant = db.Main.Get<Tenant>(long.Parse(Id(created)));
        var store = db.For(tenant);
        var admin = store.Get<User>(tenant.AdminUserId);
        Assert.Equal("USER", admin.CreatedByType);
        db.SetActor(new OpenApiApp { Id = 123, Name = "同步应用" });
        var position = new Position { Code = "PM", Name = "产品经理" };
        store.AddRange([position]);
        var saved = store.Get<Position>(position.Id);
        Assert.Equal("OPEN_API", saved.CreatedByType);
        Assert.Equal("OPEN_API", saved.UpdatedByType);
        Assert.Equal(123L, saved.CreatedBy);
        db.SetActor(admin);
        saved.Name = "产品负责人";
        saved.CreatedByType = "SYSTEM";
        store.Save(saved, saved.Version);
        var updated = store.Get<Position>(position.Id);
        Assert.Equal("OPEN_API", updated.CreatedByType);
        Assert.Equal("USER", updated.UpdatedByType);
        Assert.Equal(admin.Id, updated.UpdatedBy);
    }

    [Fact]
    public void ActorDefaultsAndDatabaseDefaultsAreExplicit()
    {
        Assert.Equal("USER", new Actor(1, "用户").ActorType);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Actor(1, "用户", "OTHER"));
        using var scope = host.Services.CreateScope();
        var main = scope.ServiceProvider.GetRequiredService<Database>().Main;
        Assert.Equal("SYSTEM", main.Rows<SystemBranding>().Single().CreatedByType);
        Assert.Equal(2, main.Db.Ado.GetInt(host.UseMySql ? """
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema=database() AND table_name='sys_tenant'
            AND column_name IN ('created_by_type','updated_by_type')
            AND is_nullable='NO' AND column_default='USER'
            """ : """
            SELECT count(*) FROM pragma_table_info('sys_tenant')
            WHERE name IN ('created_by_type','updated_by_type')
            AND [notnull]=1 AND dflt_value='''USER'''
            """));
    }
}
