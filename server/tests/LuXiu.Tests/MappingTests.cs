using LuXiu.Core;
using Mapster;
using MapsterMapper;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task MappedDirectoryOptionsOnlyExposeEnabledResources()
    {
        await NewOwner();
        foreach (var resource in new[] { "roles", "positions" })
        {
            object Entry(string code, string name, int status) => resource == "roles"
                ? new { code, name, status, sortNo = 5, dataScope = 4 }
                : new { code, name, status, sortNo = 5 };
            var enabled = await Call(resource, Entry("AUDIT", "审计", 1), 201);
            await Call(resource, Entry("INACTIVE", "已停用", 2), 201);
            var options = (await Call(resource + "/options")).AsArray();
            Assert.DoesNotContain(options, x => x!["code"]!.ToString() == "INACTIVE");
            var selected = Assert.Single(options, x => x!["code"]!.ToString() == "AUDIT")!;
            Assert.Equal(Id(enabled), Id(selected));
            Assert.Equal("审计", selected["name"]!.ToString());
            Assert.Equal(new[] { "code", "id", "name" }, selected.AsObject().Select(p => p.Key).Order());
        }
    }

    [Fact]
    public void MapsterMapsOnlyExplicitSiteAndDirectoryContracts()
    {
        using var scope = host.Services.CreateScope();
        var mapper = scope.ServiceProvider.GetRequiredService<IMapper>();
        var config = host.Services.GetRequiredService<TypeAdapterConfig>();
        Assert.Same(config, mapper.Config);
        Assert.NotSame(TypeAdapterConfig.GlobalSettings, config);
        Assert.True(config.RequireExplicitMapping);
        Assert.True(config.RequireDestinationMemberSource);

        foreach (SiteBrand brand in new SiteBrand[] { new SystemBranding(), new Tenant { SessionStamp = "private" } })
        {
            brand.Title = "晨光";
            brand.ViceTitle = "Morning";
            brand.Logo = "/logo.png";
            brand.Icp = "备案";
            brand.Copyright = "版权所有";
            brand.Watermark = "内部";
            brand.Version = 12;
            brand.LoginBackground = brand is Tenant ? "/cover.png" : null;
            var mapped = mapper.Map<IWorkspace, SiteBranding>((IWorkspace)brand);
            Assert.Equal(new SiteBranding("晨光", "Morning", "/logo.png", "内部", "备案", "版权所有", 12)
                { LoginBackground = brand.LoginBackground }, mapped);
        }

        Assert.Equal(new Option(11, "ENG", "工程师"),
            mapper.Map<Position, Option>(new Position { Id = 11, Code = "ENG", Name = "工程师" }));
        Assert.Equal(new Option(22, "FIN", "财务复核"),
            mapper.Map<Role, Option>(new Role { Id = 22, Code = "FIN", Name = "财务复核", MenuIds = [17] }));
    }
}
