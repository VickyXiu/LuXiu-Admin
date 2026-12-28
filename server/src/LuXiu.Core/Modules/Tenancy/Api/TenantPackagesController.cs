/// <summary>平台租户套餐和企业功能授权。</summary>
[Route("api/v1"), AllowCrossTenant]
public sealed partial class TenantPackagesController(TenantFeatures features, Database db, Translations translations) : Api
{
    private const string Packages = "platform.packages.view";
    private const string Manage = "platform.packages.manage";
    private const string ViewTenant = "platform.tenants.view";
    private const string EditTenant = "platform.tenants.manage";

    /// <summary>检索功能套餐。</summary>
    [HttpGet("tenant-packages"), RequirePermission(Packages, ViewTenant, EditTenant, Manage)]
    public Result<Page<TenantPackage>> List([FromQuery] Query query) => Send(features.List(query));

    /// <summary>查询企业可授权菜单树。</summary>
    [HttpGet("tenant-packages/grantable-menus"), RequirePermission(Packages, ViewTenant, EditTenant, Manage)]
    public Result<List<Menu>> Menus() => Send(translations.Menus(features.Menus(), RequestLanguage.Resolve(Request)));

    /// <summary>查询套餐详情。</summary>
    [HttpGet("tenant-packages/{id:long}"), RequirePermission(Packages, Manage)]
    public Result<TenantPackage> Detail(long id) => Send(db.Main.Get<TenantPackage>(id));

    /// <summary>创建功能套餐。</summary>
    [HttpPost("tenant-packages"), RequirePermission(Manage)]
    public Result<TenantPackage> Create(PackageInput input) => Send(features.Save(null, input));

    /// <summary>编辑功能套餐。</summary>
    [HttpPut("tenant-packages/{id:long}"), RequirePermission(Manage)]
    public Result<TenantPackage> Update(long id, PackageInput input) => Send(features.Save(id, input));

    /// <summary>启用或停用租户套餐，保留已分配的企业授权快照。</summary>
    [HttpPut("tenant-packages/{id:long}/status"), RequirePermission(Manage)]
    public Result<TenantPackage> PackageStatus(long id, StatusChange input)
    {
        var row = db.Main.Get<TenantPackage>(id);
        row.Status = Status(input.Status);
        return Send(db.Main.Save(row, input.Version));
    }

    /// <summary>删除未被企业引用的套餐。</summary>
    [HttpDelete("tenant-packages/{id:long}"), RequirePermission(Manage)]
    public Result<bool> Delete(long id)
    {
        features.Delete(id);
        return Done();
    }

    /// <summary>获取指定企业的功能授权。</summary>
    [HttpGet("tenants/{id:long}/feature-grants"), RequirePermission(ViewTenant, EditTenant)]
    public Result<TenantFeatureGrant> Current(long id) => Send(features.Detail(id));

    /// <summary>套用套餐或自定义企业功能。</summary>
    [HttpPut("tenants/{id:long}/feature-grants"), RequirePermission(EditTenant)]
    public Result<TenantFeatureGrant> UpdateFeatures(long id, FeatureInput input) => Send(features.Grant(id, input));

    /// <summary>查询授权历史。</summary>
    [HttpGet("tenants/{id:long}/feature-grants/history"), RequirePermission(ViewTenant, EditTenant)]
    public Result<Page<TenantFeatureGrantHistory>> History(long id, [FromQuery] Query query) => Send(features.History(id, query));
    /// <summary>预演授权影响。</summary>
    [HttpPost("tenants/{id:long}/feature-grants/preview"), RequirePermission(EditTenant)]
    public Result<GrantImpact> Preview(long id, FeatureInput input) => Send(features.Preview(id, input));

    /// <summary>同步绑定企业，要求同时有套餐和企业管理权限。</summary>
    [HttpPost("tenant-packages/{id:long}/sync"), RequirePermission(Manage)]
    public Result<MemberResult> Sync(long id, PackageSync input, [FromServices] Access access)
    {
        access.Require(EditTenant);
        return Send(features.Sync(id, input));
    }

    /// <summary>读取一条完整变更记录。</summary>
    [HttpGet("tenants/{id:long}/feature-grants/history/{historyId:long}"), RequirePermission(ViewTenant, EditTenant)]
    public Result<TenantFeatureGrantHistory> Change(long id, long historyId) =>
        Send(db.Main.Rows<TenantFeatureGrantHistory>().First(x => x.Id == historyId && x.TenantId == id) ?? throw Fault.Missing());
}
