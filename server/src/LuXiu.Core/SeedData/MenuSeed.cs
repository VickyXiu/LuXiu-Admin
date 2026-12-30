namespace LuXiu.Core;

/// <summary>内置菜单种子。</summary>
[SeedOrder(70)]
public sealed class MenuSeed : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main);

    /// <summary>创建全局内置菜单树。</summary>
    public static void Apply(Store db)
    {
        var existing = db.Rows<Menu>().ToList().ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
        var parents = ModuleMenuSeed.EnsureRoots(db, existing);
        var icons = existing.Values.ToDictionary(x => x.Id, x => x.Icon);
        int sort = 0;
        long Add(string code, string title, bool superAdminOnly, long parent = 0, string path = "", string permission = "",
            string titleKey = "", string icon = "")
        {
            sort += 10;
            if (existing.TryGetValue(code, out var found)) return found.Id;
            if (path != "") parent = parents[code];
            var id = SeedId.For<Menu>(code);
            icons[id] = path == "" ? icons[parent] : icon;
            return db.Add(new Menu { Id = id, Visible = true, Status = (int)CommonStatusEnum.Enabled, ParentId = parent, Code = code, Title = title, SuperAdminOnly = superAdminOnly,
                KeepAlive = code == "home", AffixTab = code == "home",
                TitleKey = titleKey, Icon = icons[id],
                RoutePath = path, PermissionCode = permission, BuiltIn = true, SortNo = sort,
                MenuType = path != "" ? "ROUTE" : permission == "" ? "GROUP" : "BUTTON" }).Id;
        }

        Add("home", "工作台", false, path: "/home", icon: "House");
        var tenants = Add("tenants", "租户管理", true, path: "/tenants", permission: "system.tenants.view", icon: "OfficeBuilding");
        Add("tenants.manage", "维护租户", true, tenants, permission: "system.tenants.manage");
        Add("menus", "菜单管理", true, path: "/menus", permission: "menus.manage", icon: "Menu");
        foreach (var (code, name, path, icon) in new[] { ("dept", "组织架构", "/orgs", "TreeSquareDot"), ("position", "岗位管理", "/positions", "Briefcase"),
                     ("role", "角色管理", "/roles", "UserSafety"), ("user", "账号管理", "/users", "Usergroup") })
        {
            var page = Add(code, name, false, path: path, permission: code + ".view", icon: icon);
            Add(code + ".manage", "维护" + name[..2], false, page, permission: code + ".manage");
            if (code == "user")
            {
                Add("user.assign", "分配角色", false, page, permission: "user.assign");
                Add("user.reset_password", "重置密码", false, page, permission: "user.reset_password");
                Add("user.unlock", "解锁账号", false, page, permission: "user.unlock");
            }
        }
        Add("user.sessions", "管理会话", false, db.Rows<Menu>().First(m => m.Code == "user").Id, permission: "user.sessions");
        var dict = Add("dict", "数据字典", false, path: "/dicts", permission: "dict.view", icon: "Notebook");
        Add("dict.manage", "维护字典", false, dict, permission: "dict.manage");
        Add("account", "个人账户", false, path: "/account", icon: "User");
        Add("oa.start", "发起申请", false, path: "/oa/start", permission: "oa.start", icon: "EditPen");
        var applications = Add("oa.instances", "我的申请", false, path: "/oa/instances", permission: "oa.instance.view", icon: "Tickets");
        var tasks = Add("oa.tasks", "审批中心", false, path: "/oa/tasks", permission: "oa.task.view", icon: "Stamp");
        var definitions = Add("oa.definitions", "流程管理", false, path: "/oa/definitions", permission: "oa.definition.view", icon: "Share");
        foreach (var (parent, code, label) in new[]
        {
            (applications, "oa.instance.withdraw", "撤回申请"), (applications, "oa.instance.remind", "催办申请"),
            (applications, "oa.instance.print", "打印审批单"), (applications, "oa.monitor", "流程监控"),
            (tasks, "oa.task.approve", "办理审批"),
            (tasks, "oa.task.transfer", "转办审批"), (tasks, "oa.task.delegate", "委派审批"),
            (tasks, "oa.task.sign", "审批加减签"), (tasks, "oa.cc.view", "查看抄送"),
            (tasks, "oa.task.cc", "抄送审批"), (tasks, "oa.delegate.manage", "管理离岗代理"),
            (definitions, "oa.definition.manage", "维护流程"), (definitions, "oa.definition.publish", "发布流程")
        }) Add(code, label, false, parent, permission: code);
        var notices = Add("t.notice", "公告管理", false, path: "/notices", permission: "notice.view", titleKey: "notice.manage.title", icon: "Promotion");
        foreach (var (action, label) in new[] { ("create", "新建公告"), ("edit", "编辑公告"), ("approve", "审批公告"),
                     ("publish", "发布公告"), ("withdraw", "撤回公告"), ("receipts.view", "查看回执") })
            Add("t.notice." + action, label, false, notices, permission: "notice." + action);
        Add("languages", "多语言管理", false, path: "/languages", permission: "languages.manage", icon: "Collection");
        Add("lang-texts", "翻译词条", false, path: "/lang-texts", permission: "languages.manage", icon: "Translate");
        Add("auth-providers", "认证集成", false, path: "/auth-providers", permission: "settings.view", icon: "Key");
        Add("regions", "行政区划", false, path: "/regions", permission: "settings.manage", icon: "Location");
        Add("site-settings", "品牌设置", false, path: "/site-settings", permission: "settings.view", icon: "Brush");
        Add("storage-configs", "对象存储", false, path: "/storage-configs", permission: "settings.manage", icon: "Files");
        Add("notification-rules", "通知规则", false, path: "/notification-rules", permission: "settings.view", icon: "Bell");
        var settings = Add("parameters", "参数配置", false, path: "/parameters", permission: "settings.view", icon: "Setting");
        Add("parameters.manage", "维护参数", false, settings, permission: "settings.manage");
        var files = Add("files", "文件资料", false, path: "/files", permission: "file.view", icon: "Folder");
        Add("files.transfer", "转交文件", false, files, permission: "file.transfer");
        Add("files.delete", "移入回收站", false, files, permission: "file.delete");
        Add("files.restore", "恢复文件", false, files, permission: "file.restore");
        Add("files.purge", "彻底删除文件", false, files, permission: "file.purge");
        Add("files.download", "下载与预览文件", false, files, permission: "file.download");
        Add("files.upload", "上传文件", false, files, permission: "file.upload");
        Add("files.manage", "管理文件", false, files, permission: "file.manage");
        Add("report-datasets", "数据集目录", false, path: "/report-datasets", permission: "datasets.manage", icon: "DataBoard");
        var audit = Add("audit-logs", "审计日志", false, path: "/audit-logs", permission: "audit.view", icon: "FileSafety");
        var monitor = Add("ops-monitor", "运维监控", false, path: "/ops-monitor", permission: "ops.view", icon: "Monitor");
        Add("ops.manage", "管理运维", false, monitor, permission: "ops.manage");
        Add("ops-tasks", "定时任务", false, path: "/ops-tasks", permission: "ops.view", icon: "Timer");
        Add("online-users", "在线用户", false, path: "/online-users", permission: "ops.view", icon: "User");
        Add("codegen", "代码生成器", false, path: "/devtools/codegen", permission: "ops.view", icon: "Tools");
        Add("form-builder", "表单构建器", false, path: "/devtools/form-builder", permission: "ops.view", icon: "EditPen");
        Add("icon-library", "图标库", false, path: "/devtools/icons", permission: "ops.view",
            titleKey: "devtools.icons.title", icon: "Picture");
        foreach (var (code, title, path, icon) in new[] { ("report", "统计报表", "/reports", "DataAnalysis"),
                     ("print", "打印模板", "/print-templates", "Printer"), ("openapi", "开放应用", "/open-api/apps", "Connection") })
        {
            var route = Add(code, title, false, path: path, permission: code + ".view", icon: icon);
            Add(code + ".manage", "维护" + title, false, route, permission: code + ".manage");
        }
        Add("openapi-calls", "开放 API 调用记录", false, path: "/open-api/calls", permission: "openapi.view", icon: "Tickets");
        var packages = Add("tenant-packages", "租户套餐", true, path: "/tenant-packages", permission: "system.packages.view", icon: "Box");
        Add("tenant-packages.manage", "维护套餐", true, packages, permission: "system.packages.manage");
        Add("audit-logs.ip", "查看完整来源地址", false, audit, permission: "audit.ip");
        Add("runtime-logs", "运行日志", false, path: "/runtime-logs", permission: "audit.view", icon: "SystemLog");
        Add("cache-monitor", "缓存监控", false, path: "/cache-monitor", permission: "ops.view", icon: "Monitor");
        Add("interface-docs", "接口文档", false, path: "/interface-docs", permission: "ops.view", icon: "Reading");
        Add("messages", "站内消息中心", false, path: "/messages", titleKey: "messages.center.title", icon: "Bell");
    }
}
