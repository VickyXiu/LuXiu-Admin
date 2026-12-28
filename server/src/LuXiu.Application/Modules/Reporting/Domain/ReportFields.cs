namespace LuXiu.Application;

internal static class ReportFields
{
    internal static readonly Dictionary<string, (string Zh, string En)> Names = new()
    {
        ["organization"] = ("组织与账号", "Organization and accounts"),
        ["notices"] = ("公告与阅读", "Notices and readership"),
        ["files"] = ("文件与存储", "Files and storage")
    };

    internal static string Source(ReportDataset d) => d.BuiltIn ? d.Code : d.SourceType.ToLowerInvariant();
    internal static string Permission(string source) => source switch
    {
        "organization" or ReportDatasetSeed.Staff or "user" => "user.view",
        "files" or "file" => "file.view",
        "notices" or "notice" => "notice.view",
        "org" => "dept.view",
        _ => throw new Fault(ErrorCodes.DatasetSourceUnsupported)
    };

    internal static string[] Keys(string source) => source switch
    {
        "organization" => ["id", "account", "realName", "department", "orgId", "orgCode", "orgName", "status", "role", "employeeStatus"],
        "notices" => ["id", "title", "orgId", "department", "status", "noticeType", "priority", "readCount", "recipientCount", "readRate"],
        "files" => ["id", "originalName", "department", "orgId", "state", "bizType", "contentType", "storageBytes"],
        ReportDatasetSeed.Staff => ["orgId", "orgCode", "orgName", "totalAccounts", "enabledAccounts", "disabledAccounts", "activeEmployees"],
        "user" => ["id", "account", "realName", "orgId", "orgName", "status", "employeeStatus"],
        "org" => ["id", "code", "name", "parentId", "status"],
        "notice" => ["id", "title", "content", "noticeType", "priority", "status"],
        "file" => ["id", "originalName", "state", "bizType", "contentType", "storageBytes"],
        _ => throw new Fault(ErrorCodes.DatasetSourceUnsupported)
    };

    internal static string[] Metrics(string source) => source switch
    {
        "notices" => ["count", "readCount", "recipientCount", "readRate"],
        "files" => ["count", "storageBytes"],
        ReportDatasetSeed.Staff => ["count", "totalAccounts", "enabledAccounts", "disabledAccounts", "activeEmployees"],
        _ => ["count"]
    };

    internal static bool Numeric(string key) => key is "count" or "readCount" or "recipientCount" or "readRate" or
        "storageBytes" or "totalAccounts" or "enabledAccounts" or "disabledAccounts" or "activeEmployees";

    internal static ReportField Describe(string key, bool english, bool aggregate = false)
    {
        var label = key switch
        {
            "id" => ("ID", "ID"), "account" => ("账号", "Account"), "realName" => ("姓名", "Full name"),
            "department" => ("所属组织", "Organization"), "orgId" => ("组织 ID", "Organization ID"),
            "orgCode" => ("组织编码", "Organization code"), "orgName" => ("组织名称", "Organization name"),
            "role" => ("角色", "Role"), "status" => ("状态", "Status"), "employeeStatus" => ("在职状态", "Employment"),
            "noticeType" => ("公告类型", "Notice type"), "title" => ("标题", "Title"), "content" => ("正文", "Body"),
            "priority" => ("优先级", "Priority"), "count" => ("数量", "Count"), "readCount" => ("已读人数", "Readers"),
            "recipientCount" => ("接收人数", "Recipients"), "readRate" => ("阅读率（%）", "Read rate (%)"),
            "originalName" => ("文件名", "File name"), "state" => ("文件状态", "File state"),
            "bizType" => ("业务分类", "Business type"), "contentType" => ("媒体类型", "Media type"),
            "storageBytes" => ("存储字节数", "Storage bytes"), "totalAccounts" => ("账号数", "Accounts"),
            "enabledAccounts" => ("启用账号", "Enabled"), "disabledAccounts" => ("停用账号", "Disabled"),
            "activeEmployees" => ("在职员工", "Active employees"), "parentId" => ("上级组织", "Parent ID"),
            "name" => ("名称", "Name"), "code" => ("编码", "Code"), _ => (key, key)
        };
        return new(key, english ? label.Item2 : label.Item1, aggregate || Numeric(key));
    }
}
