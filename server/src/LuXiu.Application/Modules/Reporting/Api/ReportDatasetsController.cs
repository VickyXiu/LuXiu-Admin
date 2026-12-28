/// <summary>报表数据集与租户授权接口。</summary>
[Route("api/v1/report-datasets"), RequirePermission("datasets.manage")]
public sealed class ReportDatasetsController(Reports reports, Database db) : Api
{
    /// <summary>分页查询数据集和已授权租户。</summary>
    [HttpGet]
    public Result<Page<ReportDataset>> List([FromQuery] Query q) => Send(reports.Catalog(q, English));
    /// <summary>列出可授权的客户租户。</summary>
    [HttpGet("tenant-options")]
    public Result<List<DatasetTenant>> Tenants() => Send(db.Main.Rows<Tenant>().Where(t => t.Id == db.Context.Owner)
        .OrderBy(t => t.Id).ToList().Select(t => new DatasetTenant(t.Id, t.Code, t.Name, t.Status)).ToList());
    /// <summary>查看数据集及授权范围。</summary>
    [HttpGet("{id:long}")]
    public Result<ReportDataset> Detail(long id) => Send(reports.Dataset(id));
    /// <summary>新增数据集。</summary>
    [HttpPost]
    public Result<ReportDataset> Create(DatasetInput input) => Send(reports.SaveDataset(null, input));
    /// <summary>编辑数据集定义。</summary>
    [HttpPut("{id:long}")]
    public Result<ReportDataset> Update(long id, DatasetInput input) => Send(reports.SaveDataset(id, input));
    /// <summary>删除数据集。</summary>
    [HttpDelete("{id:long}")]
    public Result<bool> Delete(long id)
    {
        reports.DeleteDataset(id);
        return Done();
    }
    /// <summary>更新数据集的租户授权。</summary>
    [HttpPut("{id:long}/grants")]
    public Result<ReportDataset> Grants(long id, GrantInput input) => Send(reports.Grant(id, input));
}
