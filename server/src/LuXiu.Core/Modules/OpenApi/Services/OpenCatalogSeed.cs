namespace LuXiu.Core;

/// <summary>可执行开放接口目录，启动时仅补齐新增策略。</summary>
[SeedOrder(60)]
public sealed class OpenCatalogSeed(IConfiguration cfg) : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Seed(main, cfg);

    /// <summary>范围代码与 HTTP 路由一一对应。</summary>
    public static IReadOnlyList<OpenEndpoint> All { get; } = [
        new("orgs.read", "GET", "/api/v1/open/orgs", "组织列表", "TENANT", "READ", "dept.view", "List organizations"),
        new("users.read", "GET", "/api/v1/open/users", "账号列表", "TENANT", "READ", "user.view", "List accounts"),
        new("notices.write", "POST", "/api/v1/open/notices", "创建公告草稿", "TENANT", "WRITE", "notice.create", "Create a notice draft"),
        new("system.tenant.overview", "GET", "/api/v1/open/overview", "系统租户概览", "SYSTEM", "READ", "system.tenants.view", "Get tenant overview"),
        new("system.tenant.list", "GET", "/api/v1/open/tenants", "租户列表", "SYSTEM", "READ", "system.tenants.view", "List tenants"),
        new("system.tenant.detail", "GET", "/api/v1/open/tenants/{id}", "租户详情", "SYSTEM", "READ", "system.tenants.view", "Read tenant"),
        new("system.tenant.create", "POST", "/api/v1/open/tenants", "开通租户", "SYSTEM", "ISSUE", "system.tenants.manage", "Create tenant"),
        new("system.tenant.update", "PATCH", "/api/v1/open/tenants/{id}", "更新租户", "SYSTEM", "WRITE", "system.tenants.manage", "Update tenant"),
        new("system.tenant.status", "PUT", "/api/v1/open/tenants/{id}/status", "租户状态", "SYSTEM", "WRITE", "system.tenants.manage", "Change tenant status"),
        new("system.tenant.grants.read", "GET", "/api/v1/open/tenants/{id}/grants", "租户授权", "SYSTEM", "READ", "system.tenants.view", "Read tenant features"),
        new("system.tenant.grants.write", "PUT", "/api/v1/open/tenants/{id}/grants", "修改租户授权", "SYSTEM", "WRITE", "system.tenants.manage", "Update tenant features"),
        new("system.tenant.grants.history", "GET", "/api/v1/open/tenants/{id}/grant-changes", "租户授权历史", "SYSTEM", "READ", "system.tenants.view", "List feature changes"),
        new("system.log.login.list", "GET", "/api/v1/open/system/logs/login", "登录审计列表", "SYSTEM", "READ", "audit.view", "List login logs"),
        new("system.log.operation.list", "GET", "/api/v1/open/system/logs/operations", "操作审计列表", "SYSTEM", "READ", "audit.view", "List operation logs"),
        new("tenant.department.create", "POST", "/api/v1/open/orgs", "新建组织", "TENANT", "WRITE", "dept.manage", "Create organization"),
        new("tenant.department.update", "PATCH", "/api/v1/open/orgs/{id}", "编辑组织", "TENANT", "WRITE", "dept.manage", "Edit organization"),
        new("tenant.department.status", "PUT", "/api/v1/open/orgs/{id}/status", "组织状态", "TENANT", "WRITE", "dept.manage", "Change organization status"),
        new("tenant.department.merge", "POST", "/api/v1/open/orgs/{id}/merge", "合并组织", "TENANT", "WRITE", "dept.manage", "Merge organizations"),
        new("tenant.department.delete", "DELETE", "/api/v1/open/orgs/{id}", "删除组织", "TENANT", "WRITE", "dept.manage", "Remove organization"),
        new("tenant.employee.detail", "GET", "/api/v1/open/users/{id}", "账号详情", "TENANT", "READ", "user.view", "Read account"),
        new("tenant.employee.create", "POST", "/api/v1/open/users", "新建账号", "TENANT", "ISSUE", "user.manage", "Create account"),
        new("tenant.employee.update", "PATCH", "/api/v1/open/users/{id}", "编辑账号", "TENANT", "WRITE", "user.manage", "Edit account"),
        new("tenant.employee.status", "PUT", "/api/v1/open/users/{id}/status", "账号状态", "TENANT", "WRITE", "user.manage", "Change account status"),
        new("tenant.employee.batch-transfer", "POST", "/api/v1/open/users/batch-transfer", "批量调岗", "TENANT", "WRITE", "user.manage", "Transfer accounts"),
        new("tenant.role.list", "GET", "/api/v1/open/roles", "角色列表", "TENANT", "READ", "role.view", "List roles"),
        new("tenant.role.detail", "GET", "/api/v1/open/roles/{id}", "角色详情", "TENANT", "READ", "role.view", "Read role"),
        new("tenant.role.create", "POST", "/api/v1/open/roles", "新建角色", "TENANT", "WRITE", "role.manage", "Create role"),
        new("tenant.role.update", "PUT", "/api/v1/open/roles/{id}", "编辑角色", "TENANT", "WRITE", "role.manage", "Edit role"),
        new("tenant.role.delete", "DELETE", "/api/v1/open/roles/{id}", "删除角色", "TENANT", "WRITE", "role.manage", "Remove role"),
        new("tenant.dictionary.list", "GET", "/api/v1/open/dict-types", "字典列表", "TENANT", "READ", "dict.view", "List dictionaries"),
        new("tenant.dictionary.detail", "GET", "/api/v1/open/dict-types/{typeId}", "字典详情", "TENANT", "READ", "dict.view", "Read dictionary"),
        new("tenant.dictionary.create", "POST", "/api/v1/open/dict-types", "新建字典", "TENANT", "WRITE", "dict.manage", "Create dictionary"),
        new("tenant.dictionary.update", "PATCH", "/api/v1/open/dict-types/{typeId}", "编辑字典", "TENANT", "WRITE", "dict.manage", "Edit dictionary"),
        new("tenant.dictionary.delete", "DELETE", "/api/v1/open/dict-types/{typeId}", "删除字典", "TENANT", "WRITE", "dict.manage", "Remove dictionary"),
        new("tenant.dictionary.item.list", "GET", "/api/v1/open/dict-types/{typeId}/items", "字典项列表", "TENANT", "READ", "dict.view", "List dictionary items"),
        new("tenant.dictionary.item.create", "POST", "/api/v1/open/dict-types/{typeId}/items", "新建字典项", "TENANT", "WRITE", "dict.manage", "Create dictionary item"),
        new("tenant.dictionary.item.update", "PATCH", "/api/v1/open/dict-types/{typeId}/items/{id}", "编辑字典项", "TENANT", "WRITE", "dict.manage", "Edit dictionary item"),
        new("tenant.dictionary.item.delete", "DELETE", "/api/v1/open/dict-types/{typeId}/items/{id}", "删除字典项", "TENANT", "WRITE", "dict.manage", "Remove dictionary item"),
        new("tenant.parameter.list", "GET", "/api/v1/open/params", "参数列表", "TENANT", "READ", "settings.view", "List parameters"),
        new("tenant.parameter.update", "PUT", "/api/v1/open/params/{code}", "覆盖参数", "TENANT", "WRITE", "settings.manage", "Override parameter"),
        new("tenant.notice.manage.list", "GET", "/api/v1/open/notices", "公告列表", "TENANT", "READ", "notice.view", "List notices"),
        new("tenant.notice.manage.detail", "GET", "/api/v1/open/notices/{id}", "公告详情", "TENANT", "READ", "notice.view", "Read notice"),
        new("tenant.notice.update", "PATCH", "/api/v1/open/notices/{id}", "编辑公告", "TENANT", "WRITE", "notice.edit", "Edit notice"),
        new("tenant.notice.publish", "POST", "/api/v1/open/notices/{id}/publish", "发布公告", "TENANT", "WRITE", "notice.publish", "Publish notice"),
        new("tenant.notice.schedule", "POST", "/api/v1/open/notices/{id}/schedule", "预约公告", "TENANT", "WRITE", "notice.publish", "Schedule notice"),
        new("tenant.notice.cancel", "POST", "/api/v1/open/notices/{id}/cancel-schedule", "取消预约", "TENANT", "WRITE", "notice.publish", "CancelSchedule notice"),
        new("tenant.notice.withdraw", "POST", "/api/v1/open/notices/{id}/withdraw", "撤回公告", "TENANT", "WRITE", "notice.withdraw", "Withdraw notice"),
        new("tenant.notice.delete", "DELETE", "/api/v1/open/notices/{id}", "删除公告", "TENANT", "WRITE", "notice.edit", "Remove notice"),
        new("tenant.notice.receipts", "GET", "/api/v1/open/notices/{id}/receipts", "公告回执", "TENANT", "READ", "notice.receipts.view", "List notice receipts"),
        new("tenant.notice.upload", "POST", "/api/v1/open/notices/{id}/attachment-files", "上传公告附件", "TENANT", "UPLOAD", "notice.edit", "Upload notice attachment"),
        new("tenant.file.list", "GET", "/api/v1/open/files", "文件列表", "TENANT", "READ", "file.view", "List files"),
        new("tenant.file.trash", "GET", "/api/v1/open/files/trash", "回收站", "TENANT", "READ", "file.view", "List discarded files"),
        new("tenant.file.upload", "POST", "/api/v1/open/files", "上传文件", "TENANT", "UPLOAD", "file.upload", "Upload file"),
        new("tenant.file.download", "GET", "/api/v1/open/files/{id}/download", "下载文件", "TENANT", "BINARY", "file.download", "Download file"),
        new("tenant.file.transfer", "PUT", "/api/v1/open/files/{id}/department", "转交文件", "TENANT", "WRITE", "file.transfer", "Transfer file"),
        new("tenant.file.remove", "DELETE", "/api/v1/open/files/{id}", "删除文件", "TENANT", "WRITE", "file.delete", "Delete file"),
        new("tenant.file.restore", "POST", "/api/v1/open/files/{id}/restore", "恢复文件", "TENANT", "WRITE", "file.restore", "Restore file"),
        new("tenant.file.purge", "DELETE", "/api/v1/open/files/{id}/purge", "清除文件", "TENANT", "WRITE", "file.purge", "Purge file"),
        new("tenant.audit.login.list", "GET", "/api/v1/open/logs/login", "登录审计列表", "TENANT", "READ", "audit.view", "List login logs"),
        new("tenant.audit.operation.list", "GET", "/api/v1/open/logs/operations", "操作审计列表", "TENANT", "READ", "audit.view", "List operation logs"),
        new("tenant.audit.login.detail", "GET", "/api/v1/open/logs/login/{id}", "登录审计详情", "TENANT", "READ", "audit.view", "Read login log"),
        new("tenant.audit.operation.detail", "GET", "/api/v1/open/logs/operations/{id}", "操作审计详情", "TENANT", "READ", "audit.view", "Read operation log"),
        new("tenant.notice.attachment.download", "GET", "/api/v1/open/inbox/notices/{id}/attachments/{fileId}/download", "下载公告附件", "TENANT", "BINARY", "notice.view", "Download notice attachment"),
        new("tenant.audit.login.export", "POST", "/api/v1/open/logs/login/export", "导出登录审计", "TENANT", "BINARY", "audit.view", "Export login logs"),
        new("tenant.audit.operation.export", "POST", "/api/v1/open/logs/operations/export", "导出操作审计", "TENANT", "BINARY", "audit.view", "Export operation logs"),
        new("positions.read", "GET", "/api/v1/open/positions", "岗位列表", "TENANT", "READ", "position.view", "List positions"),
        new("dicts.read", "GET", "/api/v1/open/dicts/all", "字典选项", "TENANT", "READ", "dict.view", "Get dictionary options"),
        new("reports.query", "POST", "/api/v1/open/reports/{id}/query", "报表查询", "TENANT", "READ", "report.view", "Query a report"),
        new("menus.read", "GET", "/api/v1/open/menus", "应用菜单", "TENANT", "READ", "", "Read application menus"),
        new("languages.read", "GET", "/api/v1/open/languages", "启用语种", "TENANT", "READ", "", "List active languages"),
        new("prints.render", "POST", "/api/v1/open/print-templates/{id}/render", "渲染打印模板", "TENANT", "READ", "print.view", "Render print template"),
        new("messages.read", "GET", "/api/v1/open/messages", "应用消息", "TENANT", "READ", "", "Read application inbox")
    ];

    private static readonly HashSet<string> TenantCodes = All.Where(e => e.Realm == "TENANT")
        .Select(e => e.Code).ToHashSet(StringComparer.Ordinal);

    internal static bool IsTenantEndpoint(string code) => TenantCodes.Contains(code);

    /// <summary>仅保留原三个已上线入口的初始可用状态，新能力由系统管理员逐一开放。</summary>
    public static void Seed(Store store, IConfiguration cfg)
    {
        if (!store.Rows<OpenDefaults>().Any())
        {
            var options = cfg.GetSection("OpenApi");
            store.Add(new OpenDefaults {
                Id = SeedId.For<OpenDefaults>("default"),
                RateLimitPerMin = options.SeedNumber("DefaultRequestsPerMinute", 300),
                KeyLifetimeDays = options.SeedNumber("DefaultKeyLifetimeDays", 90, max: 3650),
                IdempotencyMinutes = options.SeedNumber("IdempotencyMinutes", 1440, max: 10080),
                RetryLimit = options.SeedNumber("RetryLimit", 3, 0, 10), BatchLimit = options.SeedNumber("BatchLimit", 100, max: 100)
            });
        }
        var existing = store.Rows<EndpointPolicy>().Select(p => p.Code).ToList().ToHashSet();
        store.AddRange(All.Where(d => !existing.Contains(d.Code)).Select(d => new EndpointPolicy {
            Id = SeedId.For<EndpointPolicy>(d.Code), Code = d.Code, Enabled = d.Code is "orgs.read" or "users.read" or "notices.write", RecordMode = "SUMMARY"
        }));
    }
    /// <summary>仅支持实际执行组织数据范围的业务操作。</summary>
    public static bool SupportsDepartments(OpenEndpoint endpoint) =>
        endpoint.Permission.Split('.')[0] is "dept" or "user" or "notice" or "file" or "report" or "print";
    /// <summary>系统总览、租户开户和登录日志只支持全局范围。</summary>
    public static bool SupportsTenants(OpenEndpoint endpoint) =>
        endpoint.Realm == "SYSTEM" && endpoint.Code is not ("system.tenant.overview" or "system.tenant.create" or "system.log.login.list");
}
