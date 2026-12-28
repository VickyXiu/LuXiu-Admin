namespace LuXiu.Core;

/// <summary>按模块声明根菜单。仅为缺少的根节点分配标识。</summary>
internal static class ModuleMenuSeed
{
    private sealed record Group(string Code, string Title, string Scope, string Icon, string[] Pages);

    private static readonly Group[] Groups =
    [
        new("platform", "平台运营", "PLATFORM", "OfficeBuilding", ["tenants", "tenant-packages"]),
        new("organization", "组织与权限", "COMMON", "User", ["dept", "position", "role", "user"]),
        new("tenant-settings", "系统配置", "COMMON", "Setting",
            ["menus", "dict", "languages", "lang-texts", "parameters", "site-settings", "regions", "auth-providers"]),
        new("file-storage", "文件与存储", "COMMON", "Folder", ["storage-configs", "files"]),
        new("operations", "审计与运维", "COMMON", "Monitor",
            ["audit-logs", "runtime-logs", "ops-monitor", "ops-tasks", "online-users", "cache-monitor", "interface-docs"]),
        new("open-api", "开放接口", "COMMON", "Connection", ["openapi", "openapi-calls"]),
        new("devtools", "开发工具", "COMMON", "Tools", ["codegen", "form-builder", "icon-library"]),
        new("t.collaboration", "协作办理", "COMMON", "ChatDotRound",
            ["t.notice", "messages", "notification-rules"]),
        new("reporting", "报表与打印", "COMMON", "DataAnalysis", ["report-datasets", "report", "print"]),
        new("oa", "OA 审批", "COMMON", "Stamp", ["oa.start", "oa.instances", "oa.tasks", "oa.definitions"])
    ];

    internal static Dictionary<string, long> EnsureRoots(Store db, Dictionary<string, Menu> rows)
    {
        var parents = new Dictionary<string, long> { ["home"] = 0, ["account"] = 0 };
        foreach (var (index, group) in Groups.Index())
        {
            var sort = (index + 1) * 100;
            var code = group.Code;
            // 用户先占用新增编码时，为内置分组选择独立编码，不挂到用户菜单下。
            for (int suffix = 1; rows.TryGetValue(code, out var occupied) && !occupied.BuiltIn; suffix++)
                code = $"builtin.{group.Code}.{suffix}";
            if (!rows.TryGetValue(code, out var root))
            {
                root = db.Add(new Menu
                {
                    Code = code, Title = group.Title, Scope = group.Scope, Icon = group.Icon,
                    TitleKey = group.Code == "t.collaboration" ? "notice.group" : "",
                    Visible = true, Status = (int)CommonStatusEnum.Enabled, SortNo = sort, BuiltIn = true, MenuType = "GROUP"
                });
            }
            foreach (var page in group.Pages) parents.Add(page, root.Id);
        }
        return parents;
    }
}
