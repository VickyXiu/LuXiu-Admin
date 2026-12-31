namespace LuXiu.Core;

/// <summary>由组织模块核对组织、员工选项的实际使用情况。</summary>
public sealed class OrganizationDictionaryReferenceService : IDictionaryReferences
{
    /// <inheritdoc/>
    public bool InUse(Store store, string code, string value) => code switch
    {
        "org_type" => store.Rows<Organization>().Any(o => o.OrgType == value),
        "employee_status" => store.Rows<User>().Any(u => u.EmployeeStatus == value),
        "employment_type" => store.Rows<User>().Any(u => u.EmploymentType == value),
        _ => false
    };
}
