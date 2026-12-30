namespace LuXiu.Core;

/// <summary>内置菜单种子。</summary>
public static class MenuSeed
{
    // 只替换指定路由原有的内置图标，保留其他路由即使同名的管理员选择。
    private sealed record RouteIcon(string Name, string? Previous = null);
    private static readonly Dictionary<string, RouteIcon> CoreRouteIcons = new(StringComparer.Ordinal)
    {
        ["home"] = new("House"), ["tenants"] = new("OfficeBuilding"), ["menus"] = new("Menu"),
        ["dept"] = new("TreeSquareDot"), ["position"] = new("Briefcase"), ["role"] = new("UserSafety"),
        ["user"] = new("Usergroup"), ["dict"] = new("Notebook"), ["account"] = new("User"),
        ["lang-texts"] = new("Translate", "Document"), ["audit-logs"] = new("FileSafety", "Document"),
        ["runtime-logs"] = new("SystemLog", "Document")
    };

    private static void UpgradeIcons(Store db, IEnumerable<Menu> rows)
    {
        var missing = rows.Where(m => m.BuiltIn && CoreRouteIcons.TryGetValue(m.Code, out var icon) &&
            (string.IsNullOrWhiteSpace(m.Icon) || m.Icon == icon.Previous)).ToArray();
        if (missing.Length == 0) return;
        var tenant = db.Owner;
        db.Atomic(() =>
        {
            foreach (var row in missing)
            {
                // 同时校验原图标，避免覆盖读取后管理员刚提交的设置。
                var icon = CoreRouteIcons[row.Code].Name;
                db.Db.Updateable<Menu>().SetColumns(m => m.Icon == icon)
                    .Where(m => m.TenantId == tenant && m.Id == row.Id && m.BuiltIn && !m.IsDeleted &&
                        m.Code == row.Code && m.Icon == row.Icon).ExecuteCommand();
            }
            return true;
        });
    }

    /// <summary>平台初始化内置菜单，企业仅升级已有菜单快照的内置图标。</summary>
    public static void Apply(Store db)
    {
        if (db.Owner != Store.Platform)
        {
            // 企业菜单只在开户或调整功能授权时增减。
            var codes = CoreRouteIcons.Keys.ToArray();
            UpgradeIcons(db, db.Rows<Menu>().Where(m => m.BuiltIn && codes.Contains(m.Code)).ToList());
            return;
        }

        var existing = db.Rows<Menu>().ToList().ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
        UpgradeIcons(db, existing.Values);
        var parents = ModuleMenuSeed.EnsureRoots(db, existing);
        int sort = 0;
        long Add(string code, string title, string scope, long parent = 0, string path = "", string permission = "",
            string titleKey = "", string icon = "")
        {
            sort += 10;
            if (existing.TryGetValue(code, out var found)) return found.Id;
            if (path != "") parent = parents[code];
            return db.Add(new Menu { Visible = true, Status = (int)CommonStatusEnum.Enabled, ParentId = parent, Code = code, Title = title, Scope = scope,
                KeepAlive = code == "home", AffixTab = code == "home",
                TitleKey = titleKey, Icon = CoreRouteIcons.TryGetValue(code, out var route) ? route.Name : icon,
                RoutePath = path, PermissionCode = permission, BuiltIn = true, SortNo = sort,
                MenuType = path != "" ? "ROUTE" : permission == "" ? "GROUP" : "BUTTON" }).Id;
        }

        Add("home", "工作台", "COMMON", path: "/home");
        var tenants = Add("tenants", "租户管理", "PLATFORM", path: "/tenants", permission: "platform.tenants.view");
        Add("tenants.manage", "维护租户", "PLATFORM", tenants, permission: "platform.tenants.manage");
        Add("menus", "菜单管理", "COMMON", path: "/menus", permission: "menus.manage");
        foreach (var (code, name, path) in new[] { ("dept", "组织架构", "/orgs"), ("position", "岗位管理", "/positions"),
                     ("role", "角色管理", "/roles"), ("user", "账号管理", "/users") })
        {
            var scope = "COMMON";
            var page = Add(code, name, scope, path: path, permission: code + ".view");
            Add(code + ".manage", "维护" + name[..2], scope, page, permission: code + ".manage");
            if (code == "user")
            {
                Add("user.assign", "分配角色", scope, page, permission: "user.assign");
                Add("user.reset_password", "重置密码", scope, page, permission: "user.reset_password");
                Add("user.unlock", "解锁账号", scope, page, permission: "user.unlock");
            }
        }
        Add("user.sessions", "管理会话", "COMMON", db.Rows<Menu>().First(m => m.Code == "user").Id, permission: "user.sessions");
        var dict = Add("dict", "数据字典", "COMMON", path: "/dicts", permission: "dict.view");
        Add("dict.manage", "维护字典", "COMMON", dict, permission: "dict.manage");
        Add("account", "个人账户", "COMMON", path: "/account");
        Add("oa.start", "发起申请", "COMMON", path: "/oa/start", permission: "oa.start", icon: "EditPen");
        var applications = Add("oa.instances", "我的申请", "COMMON", path: "/oa/instances", permission: "oa.instance.view", icon: "Tickets");
        var tasks = Add("oa.tasks", "审批中心", "COMMON", path: "/oa/tasks", permission: "oa.task.view", icon: "Stamp");
        var definitions = Add("oa.definitions", "流程管理", "COMMON", path: "/oa/definitions", permission: "oa.definition.view", icon: "Share");
        foreach (var (parent, code, label) in new[]
        {
            (applications, "oa.instance.withdraw", "撤回申请"), (applications, "oa.instance.remind", "催办申请"),
            (applications, "oa.instance.print", "打印审批单"), (applications, "oa.monitor", "流程监控"),
            (tasks, "oa.task.approve", "办理审批"),
            (tasks, "oa.task.transfer", "转办审批"), (tasks, "oa.task.delegate", "委派审批"),
            (tasks, "oa.task.sign", "审批加减签"), (tasks, "oa.cc.view", "查看抄送"),
            (tasks, "oa.task.cc", "抄送审批"), (tasks, "oa.delegate.manage", "管理离岗代理"),
            (definitions, "oa.definition.manage", "维护流程"), (definitions, "oa.definition.publish", "发布流程")
        }) Add(code, label, "COMMON", parent, permission: code);
        var notices = Add("t.notice", "公告管理", "COMMON", path: "/notices", permission: "notice.view", titleKey: "notice.manage.title", icon: "Promotion");
        foreach (var (action, label) in new[] { ("create", "新建公告"), ("edit", "编辑公告"), ("approve", "审批公告"),
                     ("publish", "发布公告"), ("withdraw", "撤回公告"), ("receipts.view", "查看回执") })
            Add("t.notice." + action, label, "COMMON", notices, permission: "notice." + action);
        Add("languages", "多语言管理", "COMMON", path: "/languages", permission: "languages.manage", icon: "Collection");
        Add("lang-texts", "翻译词条", "COMMON", path: "/lang-texts", permission: "languages.manage");
        Add("auth-providers", "认证集成", "COMMON", path: "/auth-providers", icon: "Key");
        Add("regions", "行政区划", "COMMON", path: "/regions", permission: "settings.manage", icon: "Location");
        Add("site-settings", "品牌设置", "COMMON", path: "/site-settings", icon: "Brush");
        Add("storage-configs", "对象存储", "COMMON", path: "/storage-configs", permission: "settings.manage", icon: "Files");
        Add("notification-rules", "通知规则", "COMMON", path: "/notification-rules", permission: "settings.view", icon: "Bell");
        var settings = Add("parameters", "参数配置", "COMMON", path: "/parameters", permission: "settings.view", icon: "Setting");
        Add("parameters.manage", "维护参数", "COMMON", settings, permission: "settings.manage");
        var files = Add("files", "文件资料", "COMMON", path: "/files", permission: "file.view", icon: "Folder");
        Add("files.transfer", "转交文件", "COMMON", files, permission: "file.transfer");
        Add("files.delete", "移入回收站", "COMMON", files, permission: "file.delete");
        Add("files.restore", "恢复文件", "COMMON", files, permission: "file.restore");
        Add("files.purge", "彻底删除文件", "COMMON", files, permission: "file.purge");
        Add("files.download", "下载与预览文件", "COMMON", files, permission: "file.download");
        Add("files.upload", "上传文件", "COMMON", files, permission: "file.upload");
        Add("files.manage", "管理文件", "COMMON", files, permission: "file.manage");
        Add("report-datasets", "数据集目录", "COMMON", path: "/report-datasets", permission: "datasets.manage", icon: "DataBoard");
        var platformAudit = Add("audit-logs", "审计日志", "COMMON", path: "/audit-logs", permission: "audit.view");
        var monitor = Add("ops-monitor", "运维监控", "COMMON", path: "/ops-monitor", permission: "ops.view", icon: "Monitor");
        Add("ops.manage", "管理运维", "COMMON", monitor, permission: "ops.manage");
        Add("ops-tasks", "定时任务", "COMMON", path: "/ops-tasks", permission: "ops.view", icon: "Timer");
        Add("online-users", "在线用户", "COMMON", path: "/online-users", permission: "ops.view", icon: "User");
        Add("codegen", "代码生成器", "COMMON", path: "/devtools/codegen", permission: "ops.view", icon: "Tools");
        Add("form-builder", "表单构建器", "COMMON", path: "/devtools/form-builder", permission: "ops.view", icon: "EditPen");
        Add("icon-library", "图标库", "COMMON", path: "/devtools/icons", permission: "ops.view",
            titleKey: "devtools.icons.title", icon: "Picture");
        foreach (var (code, title, path, icon) in new[] { ("report", "统计报表", "/reports", "DataAnalysis"),
                     ("print", "打印模板", "/print-templates", "Printer"), ("openapi", "开放应用", "/open-api/apps", "Connection") })
        {
            var route = Add(code, title, "COMMON", path: path, permission: code + ".view", icon: icon);
            Add(code + ".manage", "维护" + title, "COMMON", route, permission: code + ".manage");
        }
        Add("openapi-calls", "开放 API 调用记录", "COMMON", path: "/open-api/calls", permission: "openapi.view", icon: "Tickets");
        var packages = Add("tenant-packages", "租户套餐", "PLATFORM", path: "/tenant-packages", permission: "platform.packages.view", icon: "Box");
        Add("tenant-packages.manage", "维护套餐", "PLATFORM", packages, permission: "platform.packages.manage");
        Add("audit-logs.ip", "查看完整来源地址", "COMMON", platformAudit, permission: "audit.ip");
        Add("runtime-logs", "运行日志", "COMMON", path: "/runtime-logs", permission: "audit.view");
        Add("cache-monitor", "缓存监控", "COMMON", path: "/cache-monitor", permission: "ops.view", icon: "Monitor");
        Add("interface-docs", "接口文档", "COMMON", path: "/interface-docs", permission: "ops.view", icon: "Reading");
        Add("messages", "站内消息中心", "COMMON", path: "/messages", titleKey: "messages.center.title", icon: "Bell");
    }
}
