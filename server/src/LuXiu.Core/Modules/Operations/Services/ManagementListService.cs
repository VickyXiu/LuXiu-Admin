namespace LuXiu.Core;

/// <summary>管理列表与导出共用相同的数据范围、过滤条件和展示脱敏。</summary>
public sealed class ManagementListService(Access access, UserService users, OrganizationService orgs, Database db, TenantExpiryService expiry, AuditService audits, DictionaryService dictionaries,
    TenantFeatureService features, ParameterService parameters, LanguageService languages)
{
    internal Page<Role> RoleRows(Query q)
    {
        var text = q.Text;
        return q.Read(access.Current.Rows<Role>().WhereIF(q.Status.HasValue, r => r.Status == q.Status)
            .WhereIF(text != "", r => r.Code.Contains(text) || r.Name.Contains(text)), "sortNo");
    }

    internal Page<User> UserRows(Query q, long? orgId, long? posId, long? roleId, string? employeeStatus)
    {
        var key = q.Text;
        var rows = users.Visible().WhereIF(q.Status.HasValue, u => u.Status == q.Status)
            .WhereIF(!string.IsNullOrEmpty(employeeStatus), u => u.EmployeeStatus == employeeStatus)
            .WhereIF(key != "", u => u.Account.Contains(key) || u.RealName.Contains(key) || u.Phone.Contains(key) || u.JobNum.Contains(key));
        if (orgId > 0)
        {
            var linked = access.Current.Rows<UserOrganization>().Where(x => x.OrgId == orgId).Select(x => x.UserId).ToList();
            rows = rows.Where(u => u.OrgId == orgId || linked.Contains(u.Id));
        }
        if (posId > 0)
        {
            var extra = access.Current.Rows<UserPosition>().Where(x => x.PosId == posId).Select(x => x.UserId).ToList();
            rows = rows.Where(x => x.PosId == posId || extra.Contains(x.Id));
        }
        if (roleId > 0)
        {
            var ids = access.Current.Rows<UserRole>().Where(x => x.RoleId == roleId).Select(x => x.UserId).ToList();
            rows = rows.Where(u => ids.Contains(u.Id));
        }
        var page = q.Read(rows, "sortNo");
        users.Present(page.Items);
        return page;
    }

    internal Page<Organization> OrganizationRows(Query q)
    {
        var key = q.Text;
        return q.Read(orgs.Visible().WhereIF(q.Status.HasValue, x => x.Status == q.Status)
            .WhereIF(key != "", x => x.Code.Contains(key) || x.Name.Contains(key)), "sortNo");
    }

    internal Page<Position> PositionRows(Query q)
    {
        var key = q.Text;
        return q.Read(access.Current.Rows<Position>().WhereIF(q.Status.HasValue, x => x.Status == q.Status)
            .WhereIF(key != "", x => x.Code.Contains(key) || x.Name.Contains(key)), "sortNo");
    }

    internal Page<Tenant> TenantRows(Query q, string? expiryBucket)
    {
        var key = q.Text;
        var rows = expiry.Filter(db.Main.Rows<Tenant>(), expiryBucket);
        if (access.ApplicationTenants is { } ids) rows = rows.Where(t => ids.Contains(t.Id));
        var page = q.Read(rows.WhereIF(q.Status != null, t => t.Status == q.Status)
            .WhereIF(key != "", t => t.Code.Contains(key) || t.Name.Contains(key) || t.Host.Contains(key)));
        foreach (var row in page.Items) expiry.Describe(row);
        return page;
    }

    internal FileContentResult Export(string resource, ExportQuery q, string? format, string language)
    {
        if (resource == "users" && !access.DirectGrant("user.view") && !access.DirectGrant("user.manage"))
            throw Fault.Denied();
        access.Require(resource switch
        {
            "users" => "user.view", "roles" => "role.view", "orgs" => "dept.view", "positions" => "position.view",
            "dict-items" => access.Super ? "dict.manage" : "dict.view",
            "parameters" => "settings.view",
            "tenant-packages" => "system.packages.view",
            "tenants" => "system.tenants.view", "audit-logs" => "audit.view", _ => throw Fault.Missing()
        });
        q.ExportAll = true;
        var contacts = resource == "orgs" ? "dept.manage" : "user.manage";
        var editOrgs = resource is "users" or "orgs" ? access.VisibleOrgs(contacts) : null;
        bool MayEdit(long id) => access.Permissions.Contains(contacts) && (editOrgs == null || editOrgs.Contains(id));
        var english = RequestLanguage.IsEnglish(language);
        string[] fields = resource switch
        {
            "users" => ["status", "employeeStatus"],
            "roles" => ["status", "dataScope"],
            "dict-items" => ["status", "isDefault"],
            "parameters" => ["orgType"],
            "audit-logs" => [],
            _ => ["status"]
        };
        var labels = new OutputLabels(dictionaries, languages, language, fields);
        string T(string key) => labels.Text(key);
        object Status(int status) => labels.Cell("status", status);
        FileContentResult Sheet<TItem>(Page<TItem> page, string[] headers, Func<TItem, object?[]> map) =>
            Workbooks.Export(format ?? q.Format, resource, headers, page.Items.Select(map));
        return resource switch
        {
            "users" => Sheet(UserRows(q, q.OrgId, q.PosId, q.RoleId, q.EmployeeStatus),
                [T("identity.login.username"), T("space.realName"), T("common.organization"), T("editor.primaryPosition"),
                 T("profile.phone"), T("common.email"), T("space.employeeStatus"), T("common.status")],
                u => [u.Account, u.RealName, u.OrgName, u.PosName, u.Phone, MayEdit(u.OrgId) ? u.Email : MaskEmail(u.Email),
                    labels.Cell("employeeStatus", u.EmployeeStatus), Status(u.Status)]),
            "dict-items" => Sheet(dictionaries.List(q.DictTypeId ?? throw new Fault(ErrorCodes.FieldRequired, ("field", "dictTypeId")), q, q.OwnerScope, language),
                [T("common.code"), T("space.label"), T("dictionary.stored"), T("dictionary.listClass"), T("dictionary.isDefault"), T("common.status")],
                d => [d.Code, d.Label, d.Value, labels.Cell("tagType", d.TagType), labels.Cell("isDefault", d.IsDefault), Status(d.Status)]),
            "parameters" => Sheet(parameters.List(q, q.GroupCode, false, labels),
                [T("common.code"), T("parameters.name"), english ? "Group code" : "分组编码", T("parameters.effective")],
                p => [p.Code, p.Name, p.GroupCode, labels.ParameterValue(p)]),
            "tenant-packages" => Sheet(features.List(q),
                [T("common.code"), T("common.name"), T("common.status"), english ? "Menu count" : "菜单数量", T("platform.remark")],
                p => [p.Code, p.Name, Status(p.Status), p.MenuIds.Length, p.Remark]),
            "roles" => Sheet(RoleRows(q), [T("common.code"), T("common.name"), T("space.dataScope"), T("common.status")],
                r => [r.Code, r.Name, labels.Cell("dataScope", r.DataScope), Status(r.Status)]),
            "orgs" => Sheet(OrganizationRows(q),
                [T("common.code"), T("common.name"), T("departments.parent") + " ID", T("common.status"), T("wave.leader"), T("profile.phone"), T("common.email")],
                row => [row.Code, row.Name, row.ParentId, Status(row.Status), row.LeaderName, MayEdit(row.Id) ? row.Phone : Mask(row.Phone ?? ""),
                    MayEdit(row.Id) ? row.Email : MaskEmail(row.Email)]),
            "positions" => Sheet(PositionRows(q), [T("common.code"), T("common.name"), T("common.status")],
                p => [p.Code, p.Name, Status(p.Status)]),
            "tenants" => Sheet(TenantRows(q, q.ExpiryBucket),
                [T("common.code"), T("common.name"), T("space.host"), T("common.status"), T("space.expireTime")],
                t => [t.Code, t.Name, t.Host, Status(t.Status), t.ExpireTime]),
            "audit-logs" => Sheet(audits.Logs(q),
                [T("monitor.createdAt"), T("space.tenant"), T("audit.actor"), T("audit.logType"), T("audit.actionType"),
                 T("monitor.path"), T("monitor.statusCode"), T("audit.traceId"), T("audit.source"), T("audit.ip"), T("wave.resource"),
                 T("monitor.method"), T("monitor.duration"), T("common.detail"), T("audit.changeDetails"), T("audit.instanceId"),
                 T("wave.exception"), T("wave.operatorId"), T("logs.targetTenant")],
                l => [l.CreatedAt, l.TenantName, l.OperatorAccount, labels.LogType(l.LogType), labels.Action(l.Action), l.RequestPath,
                    l.StatusCode, l.TraceId, T(l.Source == "ARCHIVE" ? "wave.archive" : "audit.online"), l.Ip, l.Resource, l.HttpMethod, l.DurationMs, l.Detail,
                    l.ChangesJson, l.InstanceId, l.ExceptionType, l.OperatorId, l.TargetTenantName]),
            _ => throw Fault.Missing()
        };
    }
    private static string MaskEmail(string? address) => string.IsNullOrWhiteSpace(address) ? "" :
        address.IndexOf('@') is > 0 and var at ? address[..1] + "****" + address[at..] : "******";
}
