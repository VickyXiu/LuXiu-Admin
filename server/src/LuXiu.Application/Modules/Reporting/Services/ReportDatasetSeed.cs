namespace LuXiu.Application;

/// <summary>内置报表数据集种子。</summary>
[SeedOrder(90)]
public sealed class ReportDatasetSeed : ISqlSugarEntitySeedData<ReportDataset>
{
    /// <summary>组织人员统计数据集编码。</summary>
    public const string Staff = "org_staff_summary";

    /// <summary>初始化仅含业务列的数据集。</summary>
    public IEnumerable<ReportDataset> HasData()
    {
        foreach (var (code, name) in ReportFields.Names)
        {
            var readable = ReportFields.Keys(code).Where(k => k == "orgId" || k != "id" && !k.EndsWith("Id", StringComparison.Ordinal));
            yield return new ReportDataset
            {
                Id = SeedId.For<ReportDataset>(code), Status = (int)CommonStatusEnum.Enabled,
                Code = code, Name = name.Zh, SourceType = code, BuiltIn = true,
                ColumnsJson = JsonSerializer.Serialize(readable),
                Description = code == Staff ? "按组织汇总可见账号与在职人员" : ""
            };
        }
    }
}
