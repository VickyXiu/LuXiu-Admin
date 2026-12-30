namespace LuXiu.Application;

/// <summary>内置报表数据集种子。</summary>
public sealed class ReportDatasetSeed : IModuleSeed
{
    /// <summary>组织人员统计数据集编码。</summary>
    public const string Staff = "org_staff_summary";

    // 查询和打印仍可使用源记录标识。目录只预选业务列，orgId 在编辑器中映射为组织名称。
    private static readonly Dictionary<string, (string Original, string Readable)> Columns =
        ReportFields.Names.Keys.ToDictionary(code => code, code =>
        {
            var keys = ReportFields.Keys(code);
            var readable = keys.Where(k => k == "orgId" || k != "id" && !k.EndsWith("Id", StringComparison.Ordinal));
            return (JsonSerializer.Serialize(keys), JsonSerializer.Serialize(readable));
        });

    private static bool OriginalColumns(ReportDataset row) =>
        row.BuiltIn && Columns.TryGetValue(row.Code, out var columns) &&
        columns.Original != columns.Readable && row.ColumnsJson == columns.Original;

    /// <inheritdoc/>
    public void CopyTo(TenantSnapshot snapshot) => snapshot.Copy<ReportDataset>(row =>
    {
        row.GrantConfigured = false;
        if (OriginalColumns(row)) row.ColumnsJson = Columns[row.Code].Readable;
    }, row => !row.GrantConfigured);

    /// <inheritdoc/>
    public void UpgradeTenant(Store tenant) => Ensure(tenant, createMissing: false);

    /// <summary>补齐缺失的内置报表数据集。</summary>
    public void Apply(Store main) => Ensure(main, createMissing: true);

    private static void Ensure(Store store, bool createMissing)
    {
        var codes = Columns.Keys.ToArray();
        var existing = store.Rows<ReportDataset>().Where(d => codes.Contains(d.Code)).ToList().ToDictionary(d => d.Code);
        var tenantId = store.Owner;
        foreach (var (code, name) in ReportFields.Names)
        {
            var columns = Columns[code].Readable;
            if (existing.TryGetValue(code, out var current))
            {
                // 只替换完整匹配原始种子的列清单，保留管理员的选列、排序和授权。
                if (OriginalColumns(current))
                    store.Db.Updateable<ReportDataset>().SetColumns(d => d.ColumnsJson == columns)
                        .Where(d => d.TenantId == tenantId && d.Id == current.Id && d.BuiltIn && !d.IsDeleted &&
                            d.Version == current.Version && d.ColumnsJson == current.ColumnsJson).ExecuteCommand();
                continue;
            }
            if (!createMissing) continue;
            var row = new ReportDataset
            {
                Status = (int)CommonStatusEnum.Enabled, Code = code, Name = name.Zh, SourceType = code, BuiltIn = true,
                ColumnsJson = columns
            };
            if (code == Staff) row.Description = "按组织汇总可见账号与在职人员";
            store.Add(row);
        }
    }
}
