namespace LuXiu.Application;

/// <summary>内置报表数据集种子。</summary>
public sealed class ReportDatasetSeed : IModuleSeed
{
    /// <inheritdoc/>
    public void CopyTo(TenantSnapshot snapshot) => snapshot.Copy<ReportDataset>(x => x.GrantConfigured = false,
        x => !x.GrantConfigured);

    /// <summary>组织人员统计数据集编码。</summary>
    public const string Staff = "org_staff_summary";

    /// <summary>补齐缺失的内置报表数据集。</summary>
    public void Apply(Store main)
    {
        foreach (var (code, name) in ReportFields.Names)
        {
            if (main.Rows<ReportDataset>().Any(d => d.Code == code)) continue;
            main.Add(new ReportDataset { Status = (int)CommonStatusEnum.Enabled, Code = code, Name = name.Zh, SourceType = code, BuiltIn = true,
                ColumnsJson = JsonSerializer.Serialize(ReportFields.Keys(code)) });
        }
        if (!main.Rows<ReportDataset>().Any(d => d.Code == Staff))
            main.Add(new ReportDataset { Status = (int)CommonStatusEnum.Enabled, Code = Staff, Name = "组织人员汇总", SourceType = "BUILTIN",
                Description = "按组织汇总可见账号与在职人员", BuiltIn = true,
                ColumnsJson = """["orgId","orgCode","orgName","totalAccounts","enabledAccounts","disabledAccounts","activeEmployees"]""" });
    }
}
