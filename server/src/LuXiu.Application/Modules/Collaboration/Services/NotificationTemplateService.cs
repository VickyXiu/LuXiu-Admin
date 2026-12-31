namespace LuXiu.Application;

/// <summary>当前租户的模板目录、覆写与投递快照。</summary>
public sealed class NotificationTemplateService(Database db, Access access, LanguageService languages,
    IDistributedLock locks, RuntimeSettingService settings)
{
    private static readonly string[] Channels = ["INBOX", "EMAIL"];
    private Store Current => access.Current;

    private static Fault Invalid(string field) => new(ErrorCodes.FieldFormatInvalid, ("field", field));

    private string[] Supported(IWorkspace tenant) => languages.Available(tenant).Select(l => l.Code)
        .Concat(["zh-CN", "en-US"]).Distinct().ToArray();

    private void Check(string kind, string channel, string language)
    {
        if (!NotificationPolicy.Types.Contains(kind)) throw new Fault(ErrorCodes.RuleTypeInvalid);
        if (!Channels.Contains(channel)) throw Invalid("channel");
        if (!Supported(access.Tenant).Contains(language)) throw new Fault(ErrorCodes.LanguageInvalid);
    }

    /// <summary>合并当前租户的模板覆写和内置默认值。</summary>
    public NotificationTemplateView[] List(string? businessType, string? channel, string? language)
    {
        var rows = Current.Effective<NotificationTemplate>().ToDictionary(x => (x.BusinessType, x.Channel, x.Language));
        var codes = Supported(access.Tenant);
        return (from k in NotificationPolicy.Types where string.IsNullOrEmpty(businessType) || k == businessType
                from c in Channels where string.IsNullOrEmpty(channel) || c == channel
                from l in codes where string.IsNullOrEmpty(language) || l == language
                select NotificationText.View(k, c, l, rows.GetValueOrDefault((k, c, l)))).ToArray();
    }

    private ILockLease Acquire(string kind, string channel, string language) =>
        locks.TryAcquire($"notification-template:{Current.TenantId}:{kind}:{channel}:{language}") ?? throw Fault.Conflict();

    /// <summary>按版本新建或修改一条通知模板。</summary>
    public NotificationTemplateView Save(NotificationTemplateInput input)
    {
        var (kind, channel, language) = (input.BusinessType, input.Channel, input.Language);
        Check(kind, channel, language);
        using var lease = Acquire(kind, channel, language);
        var row = Current.Effective<NotificationTemplate>(x => x.BusinessType == kind && x.Channel == channel && x.Language == language).SingleOrDefault()
            ?? new NotificationTemplate { BusinessType = kind, Channel = channel, Language = language };
        if (row.Version != input.Version) throw Fault.Conflict();
        row.TitleTemplate = Required(input.TitleTemplate, 200);
        row.BodyTemplate = Required(input.BodyTemplate, 2000);
        row.Remark = Optional(input.Remark, 255);
        row.Enabled = Present(input.Enabled);
        NotificationText.Validate(NotificationText.View(kind, channel, language, row), row.TitleTemplate, row.BodyTemplate);
        if (row.Id == 0)
        {
            row.Version = 1;
            Current.Add(row);
        }
        else Current.SaveSetting(row, input.Version);
        return NotificationText.View(kind, channel, language, row);
    }

    /// <summary>以样例变量预览待保存的模板。</summary>
    public RenderedNotification Preview(NotificationPreviewInput input)
    {
        Check(input.BusinessType, input.Channel, input.Language);
        var view = NotificationText.View(input.BusinessType, input.Channel, input.Language, null) with
        {
            TitleTemplate = Required(input.TitleTemplate, 200),
            BodyTemplate = Required(input.BodyTemplate, 2000)
        };
        NotificationText.Validate(view, view.TitleTemplate, view.BodyTemplate);
        var sample = new Dictionary<string, string>
        {
            ["title"] = input.Language == "en-US" ? "Quarterly review" : "季度评审",
            ["tenantName"] = access.Tenant.Name, ["account"] = access.User.Account,
            ["deadline"] = "2030-01-01 00:00 UTC", ["targetUrl"] = "/messages"
        };
        if (input.Variables != null)
            foreach (var (key, value) in input.Variables)
            {
                if (value == null || value.Length > 2000 || !view.Variables.Any(v => v.Name == key)) throw Invalid("variables");
                sample[key] = value;
            }
        return NotificationText.Render(view, sample);
    }

    // 批量解析实际接收人的语种，后台事件使用显式传入的业务库，不能依赖 HTTP 当前身份。
    internal Func<long, string, RenderedNotification> Prepare(Store store, long[] ids, string kind, string title,
        string path, string? tenantName, string? deadline, string? account, Notice? notice)
    {
        using var context = db.Enter(store);
        var tenant = db.Workspace(store.TenantId);
        var available = languages.Available(tenant);
        var fallback = available.FirstOrDefault(l => l.IsDefault)?.Code ?? throw new Fault(ErrorCodes.LanguageInvalid);
        var users = ids.Chunk(500).SelectMany(batch => store.Rows<User>().Where(u => batch.Contains(u.Id))
            .Select(u => new { u.Id, u.Account, u.LanguageCode }).ToList()).ToDictionary(u => u.Id);
        var rows = store.Effective<NotificationTemplate>(x => x.BusinessType == kind)
            .ToDictionary(x => (x.Channel, x.Language));
        var views = new Dictionary<(string, string), NotificationTemplateView>();
        var titles = notice == null ? [] : NoticeService.ReadTranslations(notice);
        var origin = settings.Text("web.public_origin").TrimEnd('/');
        return (id, channel) =>
        {
            if (channel == "WEBHOOK") return new(title, title);
            var user = users.GetValueOrDefault(id);
            var language = available.FirstOrDefault(l => l.Code == user?.LanguageCode)?.Code ?? fallback;
            var key = (channel, language);
            if (!views.TryGetValue(key, out var view))
                views[key] = view = NotificationText.View(kind, channel, language, rows.GetValueOrDefault(key));
            return NotificationText.Render(view, new Dictionary<string, string>
            {
                ["title"] = titles.FirstOrDefault(t => t.LangCode == language)?.Title ?? title,
                ["tenantName"] = tenantName ?? tenant.Name, ["account"] = account ?? user?.Account ?? "",
                ["deadline"] = deadline ?? "", ["targetUrl"] = channel == "EMAIL" ? origin + path : path
            });
        };
    }

    /// <summary>移除企业翻译模板覆盖。</summary>
    public NotificationTemplateView Reset(long id)
    {
        var row = Current.Setting<NotificationTemplate>(id);
        using var lease = Acquire(row.BusinessType, row.Channel, row.Language);
        Current.Reset(row);
        return NotificationText.View(row.BusinessType, row.Channel, row.Language, Current.Setting<NotificationTemplate>(id));
    }

    internal void Require(bool write)
    {
        if (write || !access.Permissions.Contains("settings.view")) access.Require("settings.manage");
    }
}
