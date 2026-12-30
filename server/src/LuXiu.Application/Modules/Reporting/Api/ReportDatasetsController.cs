/// <summary>报表数据集与租户授权接口。</summary>
[Route("api/v1/report-datasets"), RequirePermission("datasets.manage")]
public sealed class ReportDatasetsController(Reports reports, Database db) : Api
{
    /// <summary>分页查询数据集和已授权租户。</summary>
    [HttpGet]
    public Result<Page<ReportDataset>> List([FromQuery] Query q) => Send(reports.Catalog(q, English));
    /// <summary>查询目录可用的数据来源及字段，仅要求目录管理权限。</summary>
    [HttpGet("source-options")]
    public Result<ReportSourceOption[]> Sources() => Send(Reports.Sources(English));

    /// <summary>列出可授权的客户租户。</summary>
    [HttpGet("tenant-options")]
    public Result<List<DatasetTenant>> Tenants() => Send(db.Main.Rows<Tenant>().Where(t => t.Id == db.Context.Owner)
        .OrderBy(t => t.Id).ToList().Select(t => new DatasetTenant(t.Id, t.Code, t.Name, t.Status)).ToList());
    /// <summary>查看数据集及授权范围。</summary>
    [HttpGet("{id:long}")]
    public Result<ReportDataset> Detail(long id)
    {
        var row = reports.Dataset(id);
        row.SourceType = ReportFields.Source(row);
        return Send(row);
    }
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
