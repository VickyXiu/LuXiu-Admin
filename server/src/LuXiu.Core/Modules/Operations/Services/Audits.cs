using System.Text.Json.Nodes;

namespace LuXiu.Core;

/// <summary>审计日志检索和请求联查。</summary>
public sealed class Audits(Database db, Access access)
{
    /// <summary>按条件分页查询日志。</summary>
    public Page<AuditLog> Logs(AuditQuery q)
    {
        if (q.LogType is not (null or "" or "LOGIN" or "OPERATION" or "RUNTIME") || q.From > q.To)
            throw new Fault(ErrorCodes.AuditFilterInvalid);
        if (q.Realm is not (null or "" or "TENANT" or "PLATFORM") || q.Source is not (null or "" or "LIVE" or "ARCHIVE" or "ALL"))
            throw new Fault(ErrorCodes.AuditFilterInvalid);
        var reveal = q is ExportQuery { FullIp: true };
        if (reveal) access.Require("audit.ip");
        var own = access.Tenant.Id;
        var rows = db.Context.Rows<AuditLog>()
            .WhereIF(!access.Platform, x => x.TenantId == own)
            .WhereIF(q.Realm == "TENANT", x => x.TenantId != Store.Platform && x.TenantId > 0)
            .WhereIF(q.Realm == "PLATFORM", x => x.TenantId == Store.Platform || x.TenantId == 0)
            .WhereIF(q.Success == true, x => x.StatusCode < 400)
            .WhereIF(q.Success == false, x => x.StatusCode >= 400)
            .WhereIF(q.StatusCode.HasValue, x => x.StatusCode == q.StatusCode)
            .WhereIF(!string.IsNullOrEmpty(q.RequestPath), x => x.RequestPath.Contains(q.RequestPath!))
            .WhereIF(!string.IsNullOrEmpty(q.InstanceId), x => x.InstanceId == q.InstanceId)
            .WhereIF(!string.IsNullOrEmpty(q.ExceptionType), x => x.ExceptionType == q.ExceptionType)
            .WhereIF(q.TenantId.HasValue, x => x.TenantId == q.TenantId || x.TargetTenantId == q.TenantId)
            .WhereIF(!string.IsNullOrEmpty(q.OperatorAccount), x => x.OperatorAccount.Contains(q.OperatorAccount!))
            .WhereIF(!string.IsNullOrEmpty(q.Action), x => x.Action.Contains(q.Action!))
            .WhereIF(!string.IsNullOrEmpty(q.TraceId), x => x.TraceId == q.TraceId)
            .WhereIF(q.Text != "", x => x.Resource.Contains(q.Text) || x.RequestPath.Contains(q.Text) || x.Detail.Contains(q.Text) || x.Action.Contains(q.Text) || x.OperatorAccount.Contains(q.Text));
        // Rows created before classification was introduced retain their original audit fields.
        rows = q.LogType switch
        {
            "RUNTIME" => rows.Where(x => x.LogType == "RUNTIME" || (x.LogType == null && x.StatusCode >= 500)),
            "LOGIN" => rows.Where(x => x.LogType == "LOGIN" || (x.LogType == null && x.StatusCode < 500 &&
                (x.Action == "LOGIN" || x.Action == "LOGOUT" || x.Action == "REFRESH"))),
            "OPERATION" => rows.Where(x => x.LogType == "OPERATION" || (x.LogType == null && x.StatusCode < 500 &&
                x.Action != "LOGIN" && x.Action != "LOGOUT" && x.Action != "REFRESH")),
            _ => rows
        };
        if (access.ApplicationTenants is { } ids)
            rows = rows.Where(x => ids.Contains(x.TargetTenantId) || (x.TargetTenantId == 0 && ids.Contains(x.TenantId)));
        if (q is RuntimeQuery runtime)
            rows = runtime.Level?.Trim().ToUpperInvariant() switch
            {
                null or "" => rows,
                "INFO" => rows.Where(x => x.StatusCode < 400),
                "WARN" or "WARNING" => rows.Where(x => x.StatusCode >= 400 && x.StatusCode < 500),
                "ERROR" => rows.Where(x => x.StatusCode >= 500),
                _ => throw new Fault(ErrorCodes.AuditFilterInvalid)
            };
        if (q.From is { } start) rows = rows.Where(x => x.CreatedAt >= start.UtcDateTime);
        if (q.To is { } end) rows = rows.Where(x => x.CreatedAt <= end.UtcDateTime);
        q.SortOrder ??= "desc";
        Page<AuditLog> page;
        if (q.Source is "ARCHIVE" or "ALL")
        {
            var history = History(q.TraceId).Where(x => Matches(x, q));
            var combined = q.Source == "ALL" ? rows.ToList().Concat(history) : history;
            var sorted = q.SortOrder == "asc" ? combined.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
                : combined.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);
            var selected = (q.ExportAll ? sorted.Take(10001) : sorted).ToList();
            if (q.ExportAll && selected.Count > 10000) throw new Fault(ErrorCodes.ExportLimit);
            page = q.ExportAll ? new(selected, selected.Count, 1, selected.Count) : q.Slice(selected);
        }
        else page = q.Read(rows, "createdAt");
        PrepareForDisplay(page.Items, reveal, q.ExportAll);
        return page;
    }

    private void PrepareForDisplay(List<AuditLog> logs, bool reveal = false, bool export = false,
        List<ScheduledTaskLog>? tasks = null)
    {
        // 企业导出只解析当前已可见的租户，平台可额外解析获准查看的目标租户。
        IEnumerable<long>? targets = export ? [] : null;
        if (export && access.Platform)
        {
            targets = logs.Select(log => log.TargetTenantId).Where(id => id > 0);
            if (access.ApplicationTenants is { } allowed) targets = targets.Intersect(allowed);
        }
        LogTenantNames.Fill(db.Main, tasks ?? [], logs, targets);
        foreach (var item in logs)
        {
            item.LogType ??= Category(item.Action, item.StatusCode);
            if (!reveal) item.Ip = MaskIp(item.Ip);
        }
    }

    /// <summary>确定日志分类。</summary>
    public static string Category(string action, int status)
    {
        if (status >= 500) return "RUNTIME";
        return action is "LOGIN" or "LDAPLOGIN" or "OAUTHCALLBACK" or "LOGOUT" or "REFRESH" ? "LOGIN" : "OPERATION";
    }

    /// <summary>按追踪标识关联业务日志与接口调用。</summary>
    public AuditTrail Correlate(string traceId, string? source = "ALL")
    {
        var trace = Required(traceId);
        if (source is not ("LIVE" or "ARCHIVE" or "ALL")) throw new Fault(ErrorCodes.AuditFilterInvalid);
        var tenant = access.Tenant.Id;
        List<AuditLog> logs = [];
        List<OpenApiCallLog> calls = [];
        List<ScheduledTaskLog> tasks = [];
        if (source != "ARCHIVE")
        {
            logs = db.Context.Rows<AuditLog>().Where(x => x.TraceId == trace)
                .WhereIF(!access.Platform, x => x.TenantId == tenant).ToList();
            tasks = db.Context.Rows<ScheduledTaskLog>().Where(x => x.TraceId == trace).ToList();
            if (access.Permissions.Contains("openapi.view"))
                calls = access.Current.Rows<OpenApiCallLog>().Where(x => x.TraceId == trace).ToList();
        }
        if (source != "LIVE")
        {
            logs.AddRange(History(trace));
            foreach (var row in db.Context.Rows<LogArchive>().Where(x => x.TraceId == trace)
                .WhereIF(!access.Platform, x => x.TenantId == tenant).ToList())
            {
                if (row.LogType == "TASK" )
                {
                    var task = Read<ScheduledTaskLog>(row);
                    task.Source = "ARCHIVE";
                    tasks.Add(task);
                }
                if (row.LogType == "OPEN_API" && access.Permissions.Contains("openapi.view"))
                    calls.Add(Read<OpenApiCallLog>(row));
            }
        }
        PrepareForDisplay(logs, tasks: tasks);
        foreach (var call in calls) call.Ip = MaskIp(call.Ip);
        return new(trace, logs.OrderBy(x => x.CreatedAt).ToList(), calls.OrderBy(x => x.CalledAt).ToList()) { Tasks = tasks };
    }

    internal static string MaskIp(string ip) => string.IsNullOrEmpty(ip) ? "" :
        System.Net.IPAddress.TryParse(ip, out var parsed) && parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            ? string.Join(".", parsed.GetAddressBytes().Take(2)) + ".*.*" : "****";

    internal static T Read<T>(LogArchive row) => JsonSerializer.Deserialize<T>(row.Payload, JsonSerializerOptions.Web)!;

    private IEnumerable<AuditLog> History(string? trace = null, long? id = null)
    {
        var tenant = access.Tenant.Id;
        var query = db.Context.Rows<LogArchive>().Where(x => x.LogType != "TASK" && x.LogType != "OPEN_API")
            .WhereIF(!access.Platform, x => x.TenantId == tenant)
            .WhereIF(!string.IsNullOrEmpty(trace), x => x.TraceId == trace || x.TraceId == null)
            .WhereIF(id != null, x => x.Id == id);
        foreach (var archived in query.ToList())
        {
            var row = Read<AuditLog>(archived);
            row.Source = "ARCHIVE";
            row.LogType ??= Category(row.Action, row.StatusCode);
            if ((!access.Platform && (row.TenantId != tenant)) ||
                !string.IsNullOrEmpty(trace) && trace != row.TraceId) continue;
            if (access.ApplicationTenants is { } ids && !ids.Contains(row.TargetTenantId == 0 ? row.TenantId : row.TargetTenantId)) continue;
            yield return row;
        }
    }

    private static bool Matches(AuditLog x, AuditQuery q)
    {
        static bool Has(string s, string? value) => string.IsNullOrEmpty(value) || s.Contains(value, StringComparison.OrdinalIgnoreCase);
        var level = (q as RuntimeQuery)?.Level?.ToUpperInvariant();
        return (string.IsNullOrEmpty(q.LogType) || x.LogType == q.LogType) &&
            (string.IsNullOrEmpty(q.Realm) || (q.Realm == "TENANT") == (x.TenantId is > 0 and not Store.Platform)) &&
            (q.TenantId == null || q.TenantId == x.TenantId || q.TenantId == x.TargetTenantId) &&
            (q.Success == null || q.Success == (x.StatusCode < 400)) && (q.StatusCode == null || q.StatusCode == x.StatusCode) &&
            (q.From == null || x.CreatedAt >= q.From.Value.UtcDateTime) && (q.To == null || x.CreatedAt <= q.To.Value.UtcDateTime) &&
            (string.IsNullOrEmpty(q.InstanceId) || q.InstanceId == x.InstanceId) &&
            (string.IsNullOrEmpty(q.ExceptionType) || q.ExceptionType == x.ExceptionType) &&
            (string.IsNullOrEmpty(level) || (level == "WARNING" ? "WARN" : level) == x.Level) &&
            Has(x.RequestPath, q.RequestPath) && Has(x.OperatorAccount, q.OperatorAccount) && Has(x.Action, q.Action) &&
            new[] { x.RequestPath, x.OperatorAccount, x.Detail, x.Action, x.Resource }.Any(s => Has(s, q.Text));
    }

    // 仅为管理端详情补充当前可见名称，不回写历史快照，也不扩展开放接口披露范围。
    internal AuditLog DisplayDetail(long id)
    {
        var row = Detail(id);
        if (row.TenantId != access.Tenant.Id || string.IsNullOrEmpty(row.ChangesJson)) return row;
        JsonArray? entries;
        try { entries = JsonNode.Parse(row.ChangesJson) as JsonArray; }
        catch (JsonException) { return row; }
        if (entries == null) return row;

        var targets = new List<(JsonObject Entry, string Property, string Kind, long Id)>();
        foreach (var entry in entries.OfType<JsonObject>())
        {
            var kind = entry["entity"]?.ToString() ?? "";
            var reference = entry["field"]?.ToString() switch
            {
                "orgId" => nameof(Organization),
                "parentId" when kind is nameof(Organization) or nameof(Menu) or nameof(Region) => kind,
                "ownerUserId" or "userId" => nameof(User),
                "roleId" => nameof(Role),
                "posId" => nameof(Position),
                _ => ""
            };
            void Add(string key, string label, string type)
            {
                if (type.Length > 0 && long.TryParse(entry[key]?.ToString(), out var keyId) && keyId > 0)
                    targets.Add((entry, label, type, keyId));
            }
            Add("id", "entityLabel", kind);
            Add("before", "beforeLabel", reference);
            Add("after", "afterLabel", reference);
        }

        var orgs = access.VisibleOrgs("dept.view");
        var users = access.VisibleOrgs("user.view");
        foreach (var group in targets.GroupBy(t => t.Kind))
        {
            var ids = group.Select(t => t.Id).Distinct().ToArray();
            var store = db.Context;
            var names = group.Key switch
            {
                nameof(Organization) => store.Rows<Organization>().Where(o => ids.Contains(o.Id)).ToList()
                    .Where(o => orgs == null || orgs.Contains(o.Id)).ToDictionary(o => o.Id, o => o.Name),
                nameof(User) => store.Rows<User>().Where(u => ids.Contains(u.Id))
                    .Select(u => new { u.Id, u.OrgId, u.RealName }).ToList()
                    .Where(u => users == null || users.Contains(u.OrgId) || u.Id == access.User.Id)
                    .ToDictionary(u => u.Id, u => u.RealName),
                nameof(Role) when access.Permissions.Contains("role.view") => store.Rows<Role>().Where(r => ids.Contains(r.Id)).ToList().ToDictionary(r => r.Id, r => r.Name),
                nameof(Position) when access.Permissions.Contains("position.view") => store.Rows<Position>().Where(p => ids.Contains(p.Id)).ToList().ToDictionary(p => p.Id, p => p.Name),
                nameof(Menu) when access.Permissions.Contains("menus.manage") => store.Rows<Menu>().Where(m => ids.Contains(m.Id) && !m.Revoked).ToList().ToDictionary(m => m.Id, m => m.Title),
                nameof(Region) => store.Rows<Region>().Where(r => ids.Contains(r.Id)).ToList().ToDictionary(r => r.Id, r => r.Name),
                nameof(TenantPackage) when access.Platform && access.Permissions.Contains("platform.packages.view") =>
                    db.Main.Rows<TenantPackage>().Where(p => ids.Contains(p.Id)).ToList().ToDictionary(p => p.Id, p => p.Name),
                _ => null
            };
            if (names == null) continue;
            foreach (var target in group)
                if (names.TryGetValue(target.Id, out var name)) target.Entry[target.Property] = name;
        }
        row.ChangesJson = entries.ToJsonString();
        return row;
    }

    internal AuditLog Detail(long id, bool reveal = false)
    {
        var tenant = access.Tenant.Id;
        var row = db.Context.Rows<AuditLog>().WhereIF(!access.Platform, x => x.TenantId == tenant)
            .First(x => x.Id == id) ?? History(id: id).FirstOrDefault() ?? throw Fault.Missing();
        PrepareForDisplay([row], reveal);
        return row;
    }

    internal List<AuditLog> Runtime(ScheduledTaskLog execution)
    {
        var trace = execution.TraceId;
        var live = db.Context.Rows<AuditLog>().Where(x => x.TraceId == trace && x.LogType == "RUNTIME").ToList();
        var result = live.Concat(History(trace).Where(x => x.LogType == "RUNTIME")).OrderBy(x => x.CreatedAt).ToList();
        PrepareForDisplay(result);
        return result;
    }
}
