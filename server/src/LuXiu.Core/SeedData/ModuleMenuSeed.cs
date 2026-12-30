namespace LuXiu.Core;

/// <summary>按模块声明根菜单。仅为缺少的根节点分配标识。</summary>
internal static class ModuleMenuSeed
{
    private sealed record Group(string Code, string Title, bool SuperAdminOnly, string Icon, string[] Pages);

    private static readonly Group[] Groups =
    [
        new("system", "系统运营", true, "OfficeBuilding", ["tenants", "tenant-packages"]),
        new("organization", "组织与权限", false, "User", ["dept", "position", "role", "user"]),
        new("tenant-settings", "系统配置", false, "Setting",
            ["menus", "dict", "languages", "lang-texts", "parameters", "site-settings", "regions", "auth-providers"]),
        new("file-storage", "文件与存储", false, "Folder", ["storage-configs", "files"]),
        new("operations", "审计与运维", false, "Monitor",
            ["audit-logs", "runtime-logs", "ops-monitor", "ops-tasks", "online-users", "cache-monitor", "interface-docs"]),
        new("open-api", "开放接口", false, "Connection", ["openapi", "openapi-calls"]),
        new("devtools", "开发工具", false, "Tools", ["codegen", "form-builder", "icon-library"]),
        new("t.collaboration", "协作办理", false, "ChatDotRound",
            ["t.notice", "messages", "notification-rules"]),
        new("reporting", "报表与打印", false, "DataAnalysis", ["report-datasets", "report", "print"]),
        new("oa", "OA 审批", false, "Stamp", ["oa.start", "oa.instances", "oa.tasks", "oa.definitions"])
    ];

    internal static Dictionary<string, long> EnsureRoots(Store db, Dictionary<string, Menu> rows)
    {
        var parents = new Dictionary<string, long> { ["home"] = 0, ["account"] = 0 };
        foreach (var (index, group) in Groups.Index())
        {
            var sort = (index + 1) * 100;
            var code = group.Code;
            if (!rows.TryGetValue(code, out var root))
            {
                root = db.Add(new Menu
                {
                    Id = SeedId.For<Menu>(code), Code = code, Title = group.Title, SuperAdminOnly = group.SuperAdminOnly, Icon = group.Icon,
                    TitleKey = group.Code == "t.collaboration" ? "notice.group" : "",
                    Visible = true, Status = (int)CommonStatusEnum.Enabled, SortNo = sort, BuiltIn = true, MenuType = "GROUP"
                });
            }
            foreach (var page in group.Pages) parents.Add(page, root.Id);
        }
        return parents;
    }
}
