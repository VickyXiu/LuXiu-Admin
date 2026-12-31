using Row = System.Collections.Generic.Dictionary<string, object>;

namespace LuXiu.Application;

/// <summary>各事实来源都在租户连接内先求业务权限与报表权限的交集。</summary>
internal sealed class ReportFactService(Access access, UserService users, FileService files, ParameterService settings, int max, Action checkTime)
{
    private Store Store => access.Current;
    private readonly List<Row> rows = [];
    private readonly Dictionary<long, Organization> departments = access.Current.Rows<Organization>().ToList().ToDictionary(o => o.Id);

    private void Add(ReportPlan plan, Row row)
    {
        foreach (var (key, value) in plan.Filters)
        {
            if (key == "keyword")
            {
                if (!row.Values.OfType<string>().Any(s => s.Contains(value, StringComparison.OrdinalIgnoreCase))) return;
            }
            else if (!string.Equals(Convert.ToString(row[key], System.Globalization.CultureInfo.InvariantCulture),
                         value, StringComparison.OrdinalIgnoreCase)) return;
        }
        if (rows.Count >= max) throw new Fault(ErrorCodes.ReportBudget);
        rows.Add(row);
    }

    internal List<Row> Read(ReportPlan plan, Row summary, bool english)
    {
        switch (plan.Source)
        {
            case ReportDatasetSeed.Staff:
            case "organization": Employees(plan, summary, english); break;
            case "files": Library(plan); break;
            case "notices": Notices(plan); break;
            default: throw new Fault(ErrorCodes.DatasetSourceUnsupported);
        }
        return rows;
    }

    private void Employees(ReportPlan plan, Row summary, bool english)
    {
        var query = users.Visible("user.view");
        if (access.VisibleOrgs("report.view") is { } range)
        {
            var ids = range.ToArray();
            var self = access.IncludesSelf("report.view") ? access.User.Id : -1;
            query = query.Where(u => ids.Contains(u.OrgId) || u.Id == self);
        }
        var staff = plan.Source == ReportDatasetSeed.Staff;
        var roles = plan.Includes("role") ? Store.Rows<Role>().ToList().ToDictionary(r => r.Id, r => r.Name) : [];
        var cursor = 0L;
        while (true)
        {
            checkTime();
            var batch = query.Clone().Where(u => u.Id > cursor).OrderBy(u => u.Id).Take(500)
                .Select(u => new { u.Id, u.OrgId, u.Account, u.RealName, u.Status, u.EmployeeStatus }).ToList();
            if (batch.Count == 0) break;
            cursor = batch[^1].Id;
            var ids = batch.Select(u => u.Id).ToArray();
            var links = roles.Count == 0 ? null : Store.Rows<UserRole>().Where(x => ids.Contains(x.UserId)).ToList().ToLookup(x => x.UserId);
            foreach (var u in batch)
            {
                var org = departments.GetValueOrDefault(u.OrgId);
                var name = org?.Name ?? (english ? "Unassigned" : "未分配组织");
                var names = links?[u.Id].Select(x => roles.GetValueOrDefault(x.RoleId, "")).Distinct().Order().ToArray();
                foreach (var role in names is { Length: > 0 } ? names : [""])
                {
                    Row row = new() { ["id"] = u.Id.ToString(), ["orgId"] = u.OrgId.ToString(), ["orgName"] = name,
                        ["department"] = name, ["orgCode"] = org?.Code ?? "", ["account"] = u.Account, ["role"] = role,
                        ["realName"] = u.RealName, ["employeeStatus"] = u.EmployeeStatus,
                        ["status"] = u.Status == 1 ? "ENABLED" : "DISABLED" };
                    if (staff) Counts(row, [row]);
                    Add(plan, row);
                }
            }
        }
        if (!staff) return;
        Counts(summary, rows);
        var grouped = rows.GroupBy(r => r["orgId"]).Select(g =>
        {
            var first = g.First();
            Row row = new() { ["orgId"] = g.Key, ["orgName"] = first["orgName"], ["orgCode"] = first["orgCode"] };
            Counts(row, g);
            return row;
        }).OrderBy(r => r["orgCode"]).ThenBy(r => r["orgId"]).ToList();
        summary["deptCount"] = grouped.Count(r => !Equals(r["orgId"], "0"));
        rows.Clear();
        rows.AddRange(grouped);
    }

    private static void Counts(Row target, IEnumerable<Row> facts)
    {
        target["totalAccounts"] = facts.Count();
        target["enabledAccounts"] = facts.Count(r => Equals(r["status"], "ENABLED"));
        target["disabledAccounts"] = facts.Count(r => Equals(r["status"], "DISABLED"));
        target["activeEmployees"] = facts.Count(r => Equals(r["employeeStatus"], "ACTIVE"));
    }

    private void Library(ReportPlan plan)
    {
        foreach (var trash in new[] { false, true })
        {
            var query = files.Library(trash);
            if (access.VisibleOrgs("report.view") is { } range)
            {
                var ids = range.ToArray();
                var self = access.IncludesSelf("report.view") ? access.User.Id : -1;
                query = query.Where(f => ids.Contains(f.OrgId) || (f.OwnerUserId ?? f.CreatedBy) == self);
            }
            var cursor = 0L;
            while (true)
            {
                checkTime();
                var batch = query.Clone().Where(f => f.Id > cursor).OrderBy(f => f.Id).Take(500)
                    .Select(f => new { f.Id, f.OriginalName, f.OrgId, f.ContentType, f.BizType, f.SizeBytes }).ToList();
                if (batch.Count == 0) break;
                cursor = batch[^1].Id;
                foreach (var f in batch)
                    Add(plan, new() { ["id"] = f.Id.ToString(), ["orgId"] = (f.OrgId).ToString(),
                        ["department"] = departments.GetValueOrDefault(f.OrgId)?.Name ?? "",
                        ["originalName"] = f.OriginalName, ["contentType"] = f.ContentType, ["bizType"] = f.BizType,
                        ["state"] = trash ? "TRASHED" : "READY", ["storageBytes"] = f.SizeBytes });
            }
        }
    }

    private void Notices(ReportPlan plan)
    {
        var query = Store.Rows<Notice>();
        foreach (var permission in new[] { "notice.view", "report.view" })
        {
            if (access.VisibleOrgs(permission) is not { } range) continue;
            var ids = range.ToArray();
            var self = access.IncludesSelf(permission) ? access.User.Id : -1;
            query = query.Where(n => ids.Contains(n.OrgId) || n.CreatedBy == self);
        }
        var audience = new NoticeAudienceService(Store, settings.Policy("notice.audience_children") == "1");
        var cursor = 0L;
        while (true)
        {
            checkTime();
            var batch = query.Clone().Where(n => n.Id > cursor).OrderBy(n => n.Id).Take(200)
                .Select(n => new Notice { Id = n.Id, Title = n.Title, Status = n.Status, OrgId = n.OrgId,
                    NoticeType = n.NoticeType, Priority = n.Priority, AudienceJson = n.AudienceJson,
                    AudienceType = n.AudienceType, RecipientSnapshot = n.RecipientSnapshot, PublishedAt = n.PublishedAt }).ToList();
            if (batch.Count == 0) break;
            cursor = batch[^1].Id;
            var keys = batch.Select(n => n.Id).ToArray();
            var reads = Store.Rows<NoticeRead>().Where(r => keys.Contains(r.NoticeId))
                .Select(r => new { r.NoticeId, r.UserId }).ToList().ToLookup(r => r.NoticeId, r => r.UserId);
            foreach (var n in batch)
            {
                checkTime();
                var recipients = n.PublishedAt == null ? [] : audience.Current(n);
                var read = recipients.Intersect(reads[n.Id]).Count();
                Add(plan, new() { ["id"] = n.Id.ToString(), ["orgId"] = (n.OrgId).ToString(),
                    ["department"] = departments.GetValueOrDefault(n.OrgId)?.Name ?? "",
                    ["title"] = n.Title, ["status"] = n.Status, ["noticeType"] = n.NoticeType, ["priority"] = n.Priority,
                    ["readCount"] = read, ["recipientCount"] = recipients.Length, ["readRate"] = ReportPlan.Rate(read, recipients.Length) });
            }
        }
    }
}
