namespace LuXiu.Application;

/// <summary>工作台与待办汇总。</summary>
public sealed class WorkbenchService(Database db, Access access, NoticeService notices, TenantExpiryService expiry, TranslationService translations,
    MenuService menus, ParameterService parameters, OrganizationService orgs, UserService users, NotificationService messages, OnlineUserService online,
    ReportService reports, TimeProvider clock)
{
    private Store Current => access.Current;
    private long UserId => access.User.Id;

    /// <summary>保存当前用户的快捷入口。</summary>
    public List<Shortcut> Shortcuts(string language, ShortcutInput? input = null)
    {
        static IEnumerable<Menu> Routes(List<Menu> nodes)
        {
            foreach (var menu in nodes)
            {
                if (menu.MenuType == "ROUTE" && menu.RoutePath.StartsWith('/')) yield return menu;
                foreach (var child in Routes(menu.Children)) yield return child;
            }
        }
        var allowed = Routes(translations.Menus(menus.Tree(false), language)).ToDictionary(m => m.Code);
        var row = Current.Rows<UserShortcut>().First(s => s.UserId == UserId);
        string[] codes;
        if (input == null)
            codes = row == null ? allowed.Keys.Where(c => c != "home" && c != "account").Take(6).ToArray()
                : JsonSerializer.Deserialize<string[]>(row.MenuCodes)!;
        else
        {
            codes = input.MenuCodes.Distinct().ToArray();
            if (codes.Any(c => string.IsNullOrEmpty(c) || !allowed.ContainsKey(c))) throw new Fault(ErrorCodes.ShortcutInvalid);
            var json = JsonSerializer.Serialize(codes);
            if (row == null) Current.Add(new UserShortcut { UserId = UserId, MenuCodes = json });
            else if (json != row.MenuCodes)
            {
                row.MenuCodes = json;
                Current.Save(row, row.Version);
            }
        }
        return codes.Where(allowed.ContainsKey).Select(c => allowed[c])
            .Select(m => new Shortcut(m.Code, m.Title, m.TitleKey, m.Icon, m.RoutePath)).ToList();
    }

    private Todos Tasks(bool details, bool english, List<RecentNotice>? recent, string? language = null)
    {
        var todos = NoticeTasks(details, english, recent, language);
        if (!access.Permissions.Contains("oa.task.view") || !access.Permissions.Contains("oa.task.approve")) return todos;
        var uid = UserId;
        var pending = Current.Rows<OaTask>().Where(t => t.AssigneeId == uid && t.Status == "PENDING");
        var total = pending.Count();
        if (total == 0) return todos;
        todos.Groups.Add(new TodoGroup("OA_APPROVAL", total, "/oa/tasks"));
        if (details)
        {
            var tasks = pending.OrderByDescending(t => t.UpdatedAt).OrderByDescending(t => t.Id).Take(8).ToList();
            var ids = tasks.Select(t => t.InstanceId).Distinct().ToArray();
            var instances = Current.Rows<OaInstance>().Where(i => ids.Contains(i.Id))
                .Select(i => new { i.Id, i.Title, i.InitiatorName }).ToList().ToDictionary(i => i.Id);
            foreach (var t in tasks)
                if (instances.TryGetValue(t.InstanceId, out var row))
                    todos.Items.Add(new($"todo_OA_APPROVAL_{t.Id}_{t.Version}", "OA_APPROVAL", t.Id, t.Version,
                        row.Title, t.NodeName, row.InitiatorName, t.UpdatedAt, english ? "Review" : "去审批", $"/oa/tasks?taskId={t.Id}"));
        }
        return new(todos.Total + total, todos.Groups, todos.Items.OrderByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.BusinessId).Take(8).ToList());
    }

    // Each notice has at most one actionable step for a given user. Inbox delivery/read state never drives the count.
    private Todos NoticeTasks(bool details, bool english, List<RecentNotice>? recent, string? language)
    {
        if (access.IsSystem) return new(0, [], []);
        var approve = access.Permissions.Contains("notice.approve") && access.Permissions.Contains("notice.view");
        var publish = access.Permissions.Contains("notice.publish") && access.Permissions.Contains("notice.view");
        var receipts = Current.Rows<NoticeReceipt>().Where(r => r.UserId == UserId)
            .Select(r => new { r.NoticeId, r.ConfirmedAt }).ToList().ToDictionary(r => r.NoticeId, r => r.ConfirmedAt);
        var candidates = Current.Rows<Notice>().Where(n => n.Status == "PUBLISHED" ||
                (approve && n.Status == "DRAFT" && n.PublishMode == "APPROVAL") ||
                (publish && (n.Status == "APPROVED" || n.Status == "RECONFIRM")))
            .WhereIF(!details, n => n.Status != "PUBLISHED" || n.ReceiptMode != "NONE");
        var rows = details
            ? candidates.OrderByDescending(n => n.UpdatedAt).OrderByDescending(n => n.Id)
                .Select(n => new Notice { Id = n.Id, OrgId = n.OrgId, CreatedBy = n.CreatedBy, Title = n.Title, NoticeType = n.NoticeType, Priority = n.Priority,
                    ContentVersion = n.ContentVersion, CreatedByName = n.CreatedByName, UpdatedAt = n.UpdatedAt, Status = n.Status,
                    AudienceType = n.AudienceType, RecipientSnapshot = n.RecipientSnapshot, LocalizedContent = n.LocalizedContent, AudienceJson = n.AudienceJson, ReceiptMode = n.ReceiptMode, PublishedAt = n.PublishedAt })
                .ToList()
            : candidates.Select(n => new Notice { Id = n.Id, OrgId = n.OrgId, CreatedBy = n.CreatedBy, Status = n.Status, AudienceType = n.AudienceType,
                RecipientSnapshot = n.RecipientSnapshot, LocalizedContent = n.LocalizedContent, AudienceJson = n.AudienceJson, ReceiptMode = n.ReceiptMode }).ToList();
        Dictionary<string, int> counts = [];
        List<TodoItem> items = [];
        foreach (var n in rows)
        {
            if (language != null) NoticeService.Translate(n, language);
            string kind;
            if (n.Status == "PUBLISHED")
            {
                if (!notices.CanRead(n)) continue;
                bool confirmed = receipts.TryGetValue(n.Id, out var time);
                recent?.Add(new(n.Id, n.Title, n.NoticeType, n.Priority, n.PublishedAt, n.ReceiptMode, confirmed, confirmed ? time : null));
                if (confirmed || n.ReceiptMode == "NONE") continue;
                kind = "NOTICE_RECEIPT";
            }
            else
            {
                if (!notices.InRange(n, "view") || !notices.InRange(n, n.Status == "DRAFT" ? "approve" : "publish")) continue;
                kind = n.Status == "DRAFT" ? "NOTICE_APPROVAL" : "NOTICE_PUBLISH";
            }
            counts[kind] = counts.GetValueOrDefault(kind) + 1;
            if (!details || items.Count == 8) continue;
            var (step, action) = n.Status switch
            {
                "DRAFT" => english ? ("Awaiting approval", "Review") : ("草稿待审批", "去审批"),
                "APPROVED" => english ? ("Awaiting publication", "Publish") : ("已审批待发布", "去发布"),
                "RECONFIRM" => english ? ("Schedule needs review", "Review") : ("预约待重新确认", "去核对"),
                _ => english ? ("Awaiting receipt", "Read") : ("待确认回执", "去阅读")
            };
            items.Add(new($"todo_{kind}_{n.Id}_{n.ContentVersion}", kind, n.Id, n.ContentVersion,
                n.Title, step, n.CreatedByName, n.UpdatedAt, action, DeliveryRules.NoticeTarget(kind, n.Id)));
        }
        return new(counts.Values.Sum(), counts.Select(g => new TodoGroup(g.Key, g.Value,
            g.Key == "NOTICE_RECEIPT" ? "/messages?category=NOTICE" : "/notices")).ToList(), items);
    }

    /// <summary>统计当前权限下的待办。</summary>
    public PendingSummary Pending()
    {
        var todos = Tasks(false, false, null);
        return new(todos.Total, todos.Groups);
    }

    private WorkTenantPackage? Package(WorkStatistics statistics, ExpiryCalendar calendar)
    {
        if (access.IsSystem || statistics.Users is not int total || statistics.EnabledUsers is not int enabled) return null;
        var tenant = access.Tenant;
        var name = db.Main.Rows<TenantFeatureGrant>()
            .InnerJoin<TenantPackage>((g, p) => g.PackageId == p.Id)
            .Where((g, p) => g.TenantId == tenant.Id && !p.IsDeleted)
            .Select((g, p) => p.Name).First();
        return name == null ? null : new(name, tenant.ExpireTime,
            tenant.ExpireTime is { } end ? calendar.Remaining(end) : null, enabled, total);
    }

    /// <summary>汇总工作台数据。</summary>
    public WorkSummary Summary(string language)
    {
        var english = RequestLanguage.IsEnglish(language);
        var org = Current.Rows<Organization>().First(o => o.Id == access.User.OrgId)?.Name ?? "";
        var identity = new WorkIdentity(UserId, access.User.RealName, org, access.Tenant.Name, access.Super);
        var alerts = Current.Rows<Notification>().Where(n => n.RecipientId == UserId && !n.BusinessClosed &&
                n.Channel == "INBOX" && (n.LastResult == null || n.LastResult != "QUIET_HOURS") &&
                (n.BusinessType == "SYSTEM_ALERT" || n.DeliveryState == "ATTENTION"))
            .OrderByDescending(n => n.Id).Take(8).ToList().Select(n => new Alert(n.Id, n.BusinessType, n.Title,
                n.CreatedAt, DeliveryRules.Target(n.TargetPath), n.ReadAt != null)).ToList();
        List<RecentNotice> recent = [];
        var todos = Tasks(true, english, recent, language);
        var totals = access.IsSystem && access.Permissions.Contains("system.tenants.view") ? expiry.Summary(db.Main) : null;
        // 签名开放接口复用既有租户概览，应用授权不包含工作台的会话、审计和运维指标。
        var interactive = Current.Actor.ActorType == ActorTypes.User;
        var global = interactive && totals != null;
        var operations = interactive && access.Permissions.Contains("ops.view");
        bool Unrestricted(string permission) => access.Permissions.Contains(permission) && access.VisibleOrgs(permission) == null;
        var allUsers = interactive && Unrestricted("user.view");
        var showOnline = global || operations || allUsers || interactive && Unrestricted("user.sessions");
        var showTrend = global || interactive && access.Permissions.Contains("audit.view");
        var showReports = interactive && access.Permissions.Contains("report.view");
        var calendar = new ExpiryCalendar(totals?.AsOfTime ?? clock.GetUtcNow());
        var statistics = new WorkStatistics(
            totals?.EnabledCount + totals?.DisabledCount,
            access.Permissions.Contains("dept.view") ? orgs.Visible().Count() : null,
            access.Permissions.Contains("user.view") ? users.Visible().Count() : null,
            access.Permissions.Contains("user.view") ? users.Visible().Count(x => x.Status == 1) : null,
            access.Permissions.Contains("role.view") ? Current.Rows<Role>().Count() : null,
            access.Permissions.Contains("position.view") ? Current.Rows<Position>().Count() : null)
        {
            OnlineSessions = showOnline ? online.Count() : null
        };
        var summary = new WorkSummary(identity, Shortcuts(language), todos, totals,
            alerts, recent.OrderByDescending(n => n.PublishedAt).ThenByDescending(n => n.Id).Take(int.Parse(parameters.Policy("notice.home_count"))).ToList())
        {
            Unread = messages.Summary(),
            Statistics = statistics,
            TenantPackage = allUsers ? Package(statistics, calendar) : null
        };
        if (!showTrend && !operations && !showReports) return summary;
        var metrics = new WorkbenchMetricsService(Current, calendar.Now);
        // 在同一读事务中合并在线与归档记录，避免归档并发搬移造成重复计数。
        return Current.Atomic(() => summary with
        {
            ActivityTrend = showTrend ? metrics.Activity() : null,
            TaskHealth = operations ? metrics.TaskHealth() : null,
            QuickReports = showReports ? metrics.QuickReports(reports.EnabledReports(english), access.Origin.Id) : null
        });
    }
}
