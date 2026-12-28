/// <summary>当前租户行政区划与级联选项。</summary>
[Route("api/v1/regions")]
public sealed class RegionsController(Database db, Access access, PlatformSettings settings, RegionSyncWorker worker, IErrorMessageLocalizer errors) : Api
{
    private ISugarQueryable<Region> Regions => db.Context.Rows<Region>().Where(r => r.Level >= 1 && r.Level <= 4);

    private Region FindRegion(long id) => Regions.First(r => r.Id == id) ?? throw Fault.Missing();

    /// <summary>启动当前租户的高德行政区划同步，未指定层级时采用系统参数。</summary>
    [HttpPost("sync-amap"), RequirePermission("settings.manage")]
    public Result<RegionSyncStatus> SyncAmap(RegionSyncInput input)
    {
        var level = input.MaxLevel ?? settings.Number("region.sync_level");
        if (level is not (3 or 4)) throw new Fault(ErrorCodes.RegionAmapLevelInvalid);
        var provinces = AmapRegionTree.Provinces(input.ProvinceCodes);
        _ = settings.AmapKey();
        return Send(worker.Start(access, level, provinces, System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier));
    }

    /// <summary>查询当前租户最近一次高德行政区划同步进度。</summary>
    [HttpGet("sync-amap/status"), RequirePermission("settings.manage")]
    public Result<RegionSyncStatus> SyncStatus()
    {
        var state = worker.Status(access.Tenant.Id, errors, RequestLanguage.Resolve(Request));
        return Send(state.Status == "IDLE" ? state with { MaxLevel = settings.Number("region.sync_level") } : state);
    }

    /// <summary>按父级懒加载，省略父级时跨层级查询。</summary>
    [HttpGet]
    public Result<List<Region>> List(long? parentId, string? keyword, int? level, int? status, bool enabledOnly = false)
    {
        var key = Optional(keyword, 100);
        var rows = Regions.WhereIF(parentId.HasValue, r => r.ParentId == parentId)
            .WhereIF(level.HasValue, r => r.Level == level).WhereIF(status.HasValue, r => r.Status == status)
            .WhereIF(enabledOnly, r => r.Status == 1)
            .WhereIF(key != "", r => r.Name.Contains(key) || r.ShortName.Contains(key) || r.Code.Contains(key))
            .OrderBy(r => r.SortNo).OrderBy(r => r.Code).ToList();
        foreach (var batch in rows.Chunk(500))
        {
            var ids = batch.Select(x => x.Id).ToArray();
            var parents = Regions.Where(x => ids.Contains(x.ParentId))
                .WhereIF(enabledOnly, x => x.Status == 1).Select(x => x.ParentId).Distinct().ToList().ToHashSet();
            foreach (var row in batch) row.HasChildren = parents.Contains(row.Id);
        }
        return Send(rows);
    }

    private IEnumerable<Region> PathToRoot(long id, long excluded)
    {
        HashSet<long> visited = [excluded];
        while (id != 0)
        {
            if (!visited.Add(id)) throw new Fault(ErrorCodes.RegionCycle);
            var node = FindRegion(id);
            yield return node;
            id = node.ParentId;
        }
    }

    /// <summary>查看区划和从省级至自身的路径。</summary>
    [HttpGet("{id:long}")]
    public Result<Region> Detail(long id)
    {
        var row = FindRegion(id);
        row.Ancestors = PathToRoot(row.ParentId, id).Reverse().Append(row)
            .Select(x => new RegionNode(x.Id, x.ParentId, x.Code, x.Name, x.Level)).ToArray();
        row.HasChildren = Regions.Any(x => x.ParentId == id);
        return Send(row);
    }
}
