using Yitter.IdGenerator;

namespace LuXiu.Core;

/// <summary>先获取并校验完整区划树，再在当前租户单个事务内完成变更与审计。</summary>
public sealed class RegionSyncService(Database db, RuntimeSettingService settings, AmapDistrictService client)
{
    internal async Task<RegionSyncStatus> Run(RegionSyncStatus status, Action<RegionSyncStatus> progress,
        Action<RegionSyncStatus> audit, CancellationToken token)
    {
        var key = settings.AmapKey();
        var tree = new AmapRegionTree(await client.Read("100000", 3, key, token), status.ProvinceCodes);
        status = status with { TotalBatches = 1 + (status.MaxLevel == 4 ? tree.Cities.Count : 0) };
        void Advance()
        {
            var completed = status.CompletedBatches + 1;
            status = status with { CompletedBatches = completed, TotalCount = tree.Nodes.Count,
                ProgressPercent = Math.Min(99, completed * 100 / status.TotalBatches) };
            progress(status);
        }
        Advance();
        if (status.MaxLevel == 4)
        {
            foreach (var city in tree.Cities)
            {
                tree.AddStreets(city, await client.Read(city.QueryCode, 2, key, token));
                Advance();
            }
        }

        var store = db.Context;
        return store.Atomic(() =>
        {
            var counts = Apply(store, tree, token);
            var done = status with { Status = "SUCCEEDED", FinishedAt = DateTime.UtcNow, ProgressPercent = 100,
                CreatedCount = counts.Created, UpdatedCount = counts.Updated,
                UnchangedCount = tree.Nodes.Count - counts.Created - counts.Updated };
            audit(done);
            token.ThrowIfCancellationRequested();
            return done;
        });
    }

    private static (int Created, int Updated) Apply(Store store, AmapRegionTree tree, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var current = new Dictionary<string, Region>(StringComparer.OrdinalIgnoreCase);
        foreach (var codes in tree.Nodes.Select(n => n.Code).Chunk(500))
        {
            token.ThrowIfCancellationRequested();
            foreach (var row in store.Rows<Region>().Where(r => codes.Contains(r.Code)).ToList())
                current.Add(row.Code, row);
        }
        var ids = tree.Nodes.ToDictionary(n => n.Code,
            n => current.TryGetValue(n.Code, out var row) ? row.Id : YitIdHelper.NextId());
        List<Region> created = [], updated = [];
        foreach (var n in tree.Nodes)
        {
            var parent = n.Parent == null ? 0 : ids[n.Parent];
            if (current.TryGetValue(n.Code, out var row))
            {
                if (row.ParentId == parent && row.Level == n.Level && row.SortNo == n.SortNo &&
                    row.Name == n.Name && row.ShortName == n.ShortName) continue;
                row.Version++;
                row.UpdatedAt = DateTime.UtcNow;
                store.Actor.StampUpdate(row);
                updated.Add(row);
            }
            else
            {
                row = new Region { Id = ids[n.Code], Code = n.Code };
                created.Add(row);
            }
            row.Name = n.Name;
            row.ShortName = n.ShortName;
            row.ParentId = parent;
            row.Level = n.Level;
            row.SortNo = n.SortNo;
        }
        foreach (var batch in created.Chunk(500))
        {
            token.ThrowIfCancellationRequested();
            store.AddRange(batch);
        }
        foreach (var batch in updated.Chunk(100))
        {
            token.ThrowIfCancellationRequested();
            store.Db.Updateable(batch).UpdateColumns(r => new { r.ParentId, r.Level, r.SortNo, r.Name, r.ShortName,
                r.Version, r.UpdatedAt, r.UpdatedBy, r.UpdatedByName, r.UpdatedByType })
                .WhereColumns(r => new { r.Id, r.TenantId }).ExecuteCommand();
        }
        return (created.Count, updated.Count);
    }
}
