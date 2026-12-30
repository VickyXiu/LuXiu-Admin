using System.Globalization;

namespace LuXiu.Core;

/// <summary>系统参数目录。种子内置业务初值，已保存的有效记录优先。</summary>
[SeedOrder(10)]
public sealed class ParameterSeed(IConfiguration cfg) : IModuleSeed
{
    void IModuleSeed.Apply(Store main) => Apply(main, cfg);

    /// <summary>最小密码长度参数编码。</summary>
    public const string PasswordMinimum = "password.minLength";
    /// <summary>上传大小限制参数编码。</summary>
    public const string MaxUpload = "file.maxUploadMB";
    /// <summary>公开站点标题参数编码。</summary>
    public const string SiteTitle = "site.title";
    /// <summary>通用分页条数参数编码。</summary>
    public const string PageSize = "pagination.defaultSize";
    internal const string ApprovalInterval = "oa.sla_scan_ms";
    /// <summary>登录失败阈值参数编码。</summary>
    public const string Attempts = "login.maxAttempts";
    /// <summary>登录锁定时长参数编码。</summary>
    public const string LockMinutes = "login.lockMinutes";

    /// <summary>找回密码或确认邮箱的链接有效期（分钟），不作为后台参数入库。</summary>
    public const int AccountLinkMinutes = 30;

    private record Definition(string Code, string? Key, string Name, string Group, bool Tenant, int Min, int Max, int InitialValue);

    private static readonly Definition[] Numbers =
    [
        new("codegen.in_list", null, "新列加入列表", "codegen", true, 0, 1, 1),
        new("codegen.in_form", null, "新列加入表单", "codegen", true, 0, 1, 1),
        new(ApprovalInterval, null, "审批时限扫描间隔（毫秒）", "oa", true, 1000, 3600000, 60000),
        new("oa.webhook_retries", null, "审批回调重试次数", "oa", true, 0, 10, 4),
        new("oa.remind_seconds", null, "审批催办间隔（秒）", "oa", true, 1, 86400, 300),
        new("watermark.enabled", null, "启用工作台水印", "watermark", true, 0, 1, 1),
        new("watermark.gap_x", null, "水印横向间距（像素）", "watermark", true, 80, 600, 200),
        new("watermark.gap_y", null, "水印纵向间距（像素）", "watermark", true, 80, 600, 160),
        new("watermark.opacity", null, "水印透明度（百分比）", "watermark", true, 2, 30, 7),
        new("watermark.font_size", null, "水印字号（像素）", "watermark", true, 10, 28, 14),
        new("region.sync_level", null, "区划同步层级", "region", true, 3, 4, 4),
        new("org.root_sort_no", null, "开户根组织排序", "org", false, 0, int.MaxValue, 0),
        new("notice.home_count", "NoticeHomeCount", "首页公告条数", "notice", true, 1, 10, 5),
        new("auth.session_idle_minutes", "AuthSessionIdleMinutes", "会话空闲时限（分钟）", "auth", true, 1, 2147483647, 60),
        new("auth.session_max_minutes", "AuthSessionMaxMinutes", "会话最长时限（分钟）", "auth", true, 1, 2147483647, 720),
        new("auth.session_limit", "AuthSessionLimit", "同一账号会话上限（0 为不限）", "auth", true, 0, 2147483647, 0),
        new("auth.minimum_score", "AuthMinimumScore", "账号密码强度分数", "auth", true, 0, 4, 3),
        new("auth.check_score_on_login", "AuthCheckScoreOnLogin", "登录后检查密码强度", "auth", true, 0, 1, 1),
        new("auth.wait_threshold", "AuthWaitThreshold", "等待起始失败次数", "auth", true, 1, 2147483647, 5),
        new("auth.wait_minutes", "AuthWaitMinutes", "失败等待时长（分钟）", "auth", true, 1, 2147483647, 5),
        new("auth.temporary_minutes", "AuthTemporaryMinutes", "一次性口令有效分钟数", "auth", true, 1, 2147483647, 30),
        new("org.dept_disable_members", "OrgDeptDisableMembers", "停用前检查启用账号", "org", true, 0, 1, 1),
        new("org.dept_disable_children", "OrgDeptDisableChildren", "停用前检查启用下级", "org", true, 0, 1, 1),
        new("dict.allow_disable_referenced", "DictAllowDisableReferenced", "允许停用已引用字典项", "dict", true, 0, 1, 1),
        new("notice.audience_children", "NoticeAudienceChildren", "公告自动包含下级组织", "notice", true, 0, 1, 0),
        new("file.recycle_days", "FileRecycleDays", "回收站保留天数", "file", true, 1, 2147483647, 30),
        new("branding.allow_tenant_select", null, "登录页允许选择租户", "branding", false, 0, 1, 1),
        new("captcha.enabled", null, "启用登录验证码", "captcha", false, 0, 1, 1),
        new("captcha.ttl_seconds", null, "验证码有效期（秒）", "captcha", false, 1, 86400, 120),
        new("captcha.issue_window_seconds", null, "验证码签发窗口（秒）", "captcha", false, 1, 86400, 60),
        new("captcha.issue_limit", null, "窗口内签发上限", "captcha", false, 1, 2147483647, 60),
        new("mail.port", null, "邮件服务端口", "mail", false, 1, 65535, 587),
        new("mail.delivery_interval_ms", null, "邮件投递间隔（毫秒）", "mail", false, 1, 2147483647, 2000),
        new("mail.delivery_batch_size", null, "邮件单批投递上限", "mail", false, 1, 2147483647, 20),
        new("mail.connect_timeout_ms", null, "邮件连接超时（毫秒）", "mail", false, 1, 2147483647, 5000),
        new("mail.read_timeout_ms", null, "邮件读取超时（毫秒）", "mail", false, 1, 2147483647, 5000),
        new("mail.write_timeout_ms", null, "邮件写入超时（毫秒）", "mail", false, 1, 2147483647, 5000),
        new("file.probe_timeout_ms", null, "存储探活超时（毫秒）", "file", false, 1, 2147483647, 3000),
        new("excel.import.max_upload_bytes", null, "导入文件上限（字节）", "excel", false, 1, 2147483647, 5242880),
        new("excel.import.max_rows", null, "导入行数上限", "excel", false, 1, 2147483647, 500),
        new("pagination.max_size", null, "普通列表分页上限", "pagination", false, 1, 2147483647, 100),
        new("localization.max_interface_text_length", null, "界面译文长度上限", "localization", false, 1, 2147483647, 2000),
        new("log_archive.batch_size", null, "日志归档批量条数", "log_archive", false, 1, 2147483647, 250),
        new("log_archive.max_run_seconds", null, "日志归档运行时限（秒）", "log_archive", false, 1, 4294967, 1800),
        new("notice.batch_size", null, "公告发布单批条数", "notice", false, 1, 2147483647, 100),
        new("report.default_page_size", null, "报表默认页大小", "report", true, 1, 10000, 20),
        new("report.max_page_size", null, "报表单页行数上限", "report", true, 1, 10000, 200),
        new("report.max_source_rows", null, "报表源记录上限", "report", true, 1, 1000000, 10000),
        new("report.max_export_rows", null, "报表导出行数上限", "report", true, 1, 10000, 5000),
        new("report.max_dimensions", null, "报表分组维度上限", "report", true, 1, 64, 8),
        new("report.query_timeout_ms", null, "报表查询超时（毫秒）", "report", true, 1, 3600000, 5000),
        new("print.max_width", null, "打印画布宽度上限", "print", true, 1, 10000, 2000),
        new("print.max_height", null, "打印画布高度上限", "print", true, 1, 10000, 3000),
        new("print.max_elements", null, "打印元素个数上限", "print", true, 1, 1000, 100),
        new("print.max_text_length", null, "打印文本长度上限", "print", true, 1, 16000, 2000),
        new(PageSize, "DefaultPageSize", "默认分页大小", "site", true, 1, 100, 20),
        new(MaxUpload, "MaxUploadMB", "文件上传上限（MB）", "file", false, 1, 100, 10),
        new(Attempts, "LoginMaxAttempts", "登录失败锁定次数", "security", false, 1, 100, 5),
        new(LockMinutes, "LoginLockMinutes", "登录锁定分钟数", "security", false, 1, 1440, 15),
        new(PasswordMinimum, "PasswordMinLength", "密码最小长度", "security", false, 8, 128, 8)
    ];

    private static int? Parse(Definition d, string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= d.Min && n <= d.Max ? n : null;

    internal const string AmapKey = "region.amap_key";
    private record Choice(string Code, string? Path, string Name, string[] Options, string InitialValue,
        bool Tenant = true, bool Secret = false);
    private static readonly Choice[] Choices =
    [
        new("org.root_type", null, "开户根组织类型", ["101","201","301","401","501"], "201", Tenant: false),
        new(AmapKey, null, "高德地图 Web 服务 Key", [], "", Tenant: true, Secret: true),
        new("captcha.mode", null, "验证码模式", ["ALTCHA", "ANIMATED", "ARITHMETIC", "TURNSTILE"], "ARITHMETIC", Tenant: false),
        new("captcha.site_key", null, "外部验证站点键", [], "", Tenant: false),
        new("captcha.secret", null, "外部验证密钥", [], "", Tenant: false, Secret: true),
        new("captcha.verify_url", null, "外部验证地址", [], "https://challenges.cloudflare.com/turnstile/v0/siteverify", Tenant: false),
        new("mail.mode", null, "邮件投递模式", ["CAPTURE", "SMTP"], "CAPTURE", Tenant: false),
        new("mail.capture_from", null, "捕获邮件发件地址", [], "noreply@localhost.invalid", Tenant: false),
        new("mail.capture_folder", null, "邮件捕获目录", [], "", Tenant: false),
        new("mail.host", null, "邮件服务器", [], "", Tenant: false),
        new("mail.transport", null, "邮件加密方式", ["STARTTLS", "SMTPS"], "STARTTLS", Tenant: false),
        new("mail.from", null, "邮件发件地址", [], "", Tenant: false),
        new("mail.username", null, "邮件登录名", [], "", Tenant: false),
        new("mail.password", null, "邮件登录密码", [], "", Tenant: false, Secret: true),
        new("web.public_origin", null, "站内链接公开来源", [], "", Tenant: false),
        new("file.preview_media_types", null, "文件预览媒体类型", [], "image/jpeg,image/png,image/gif,image/webp,image/bmp,image/avif,application/pdf,text/plain", Tenant: false),
        new("notification.allowed_webhook_origins", null, "允许的回调来源", [], "", Tenant: false),
        new("log_archive.zone", null, "日志归档时区", [], "Asia/Shanghai", Tenant: false),
        new(SiteTitle, "ParameterSeed:SiteTitle", "站点标题", [], "LuXiu"),
        new("auth.credential_delivery", "ParameterSeed:CredentialDelivery", "一次性凭据交付方式", ["MANUAL", "EMAIL"], "MANUAL"),
        new("auth.logout_mode", "ParameterSeed:LogoutMode", "退出方式", ["CURRENT", "ALL", "BOTH"], "BOTH"),
        new("auth.session_admin", "ParameterSeed:SessionAdmin", "管理端下线方式", ["SELF", "ALL", "BOTH"], "BOTH"),
        new("auth.session_limit_apply", "ParameterSeed:AuthSessionLimitApply", "会话上限变更生效方式", ["NEXT_LOGIN", "IMMEDIATE"], "NEXT_LOGIN"),
        new("auth.session_time_apply", "ParameterSeed:AuthSessionTimeApply", "会话时长变更生效方式", ["NEW_ONLY", "NEXT_REQUEST"], "NEW_ONLY"),
        new("auth.recovery_mode", "ParameterSeed:AuthRecoveryMode", "个人账号密码找回", ["ADMIN", "EMAIL"], "ADMIN"),
        new("auth.admin_grant_mode", "ParameterSeed:AuthAdminGrantMode", "个人管理员授权方式", ["DEDICATED", "PERSONAL_ALLOWED"], "DEDICATED"),
        new("auth.dedicated_reset_mode", "ParameterSeed:AuthDedicatedResetMode", "专用管理员重置方式", ["SYSTEM", "PERSONAL_ALLOWED"], "SYSTEM"),
        new("auth.admin_demotion_mode", "ParameterSeed:AuthAdminDemotionMode", "管理员降级后的角色", ["RESTORE", "MANUAL"], "RESTORE"),
        new("org.transfer_target_scope", "ParameterSeed:OrgTransferTargetScope", "调岗目标组织范围", ["TENANT_ENABLED", "OPERATION_SCOPE"], "TENANT_ENABLED"),
        new("org.transfer_asset_owner", "ParameterSeed:OrgTransferAssetOwner", "账号调岗历史资源归属", ["KEEP", "MOVE"], "KEEP"),
        new("org.merge_asset_owner", "ParameterSeed:OrgMergeAssetOwner", "组织合并历史资源归属", ["KEEP", "MOVE"], "MOVE"),
        new("org.merge_notice_audience", "ParameterSeed:OrgMergeNoticeAudience", "组织合并公告受众规则", ["KEEP", "MOVE"], "KEEP"),
        new("notice.publish_mode", "ParameterSeed:NoticePublishMode", "公告发布审批", ["DIRECT", "APPROVAL"], "DIRECT"),
        new("notice.content_format", "ParameterSeed:NoticeContentFormat", "新公告正文格式", ["HTML", "PLAIN"], "HTML"),
        new("notice.receipt_mode", "ParameterSeed:NoticeReceiptMode", "公告回执方式", ["NONE", "AUTO", "MANUAL"], "AUTO"),
        new("file.blocked_extensions", "ParameterSeed:FileBlockedExtensions", "禁止上传扩展名", [], ""),
        new("notice.audience_mode", "ParameterSeed:NoticeAudienceMode", "定向公告受众", ["CURRENT_DEPT", "SNAPSHOT"], "CURRENT_DEPT"),
        new("notice.missed_schedule", "ParameterSeed:NoticeMissedSchedule", "停机后公告预约处理", ["AUTO", "RECONFIRM"], "AUTO"),
        new("notice.attachment_source", "ParameterSeed:NoticeAttachmentSource", "公告附件来源", ["DIRECT", "LIBRARY", "BOTH"], "BOTH"),
        new("file.allowed_extensions", "ParameterSeed:FileAllowedExtensions", "可上传扩展名（空为不限）", [], ""),
        new("tenant.expiry_reminder_days", "Tenants:ReminderDays", "到期提醒提前天数", [], "7,1"),
        new("tenant.expiry_reminder_channel", "Tenants:ReminderChannel", "到期提醒渠道", ["IN_APP", "EMAIL", "BOTH"], "BOTH"),
    ];
    internal static bool Accepts(string code, string value)
    {
        if (Numbers.FirstOrDefault(d => d.Code == code) is { } number) return Parse(number, value).HasValue;
        static bool Origin(string text) => Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback) &&
            uri.UserInfo == "" && uri.PathAndQuery == "/" && uri.Fragment == "";
        return code switch
        {
            "captcha.verify_url" => Uri.TryCreate(value, UriKind.Absolute, out var url) &&
                url.Scheme == Uri.UriSchemeHttps && url.UserInfo == "" && url.Fragment == "",
            "web.public_origin" => value == "" || Origin(value),
            "notification.allowed_webhook_origins" => value == "" || value.Split(',', StringSplitOptions.TrimEntries).All(Origin),
            "file.preview_media_types" => FilePreview.ParseTypes(value).All(FilePreview.Types.Contains),
            "log_archive.zone" => TimeZoneInfo.TryFindSystemTimeZoneById(value, out _),
            "mail.capture_from" or "mail.from" => code == "mail.from" && value == "" ||
                System.Net.Mail.MailAddress.TryCreate(value, out _),
            "mail.host" => value == "" || Uri.CheckHostName(value) != UriHostNameType.Unknown,
            "mail.capture_folder" => !value.Contains('\0') && !value.Replace('\\', '/').Split('/').Contains(".."),
            AmapKey => value.Length <= 128 && !value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)),
            "captcha.site_key" or "captcha.secret" or "mail.password" or "mail.username" => !value.Any(char.IsControl),
            SiteTitle => !string.IsNullOrWhiteSpace(value) && value.Length <= 16000,
            "tenant.expiry_reminder_days" => value.Split(',').All(x => int.TryParse(x, out var day) && day is >= 1 and <= 36500),
            "file.allowed_extensions" or "file.blocked_extensions" => value.Length <= 1000 && (value.Length == 0 || value.Split(',').All(x =>
                System.Text.RegularExpressions.Regex.IsMatch(x.Trim(), @"^\.?[a-zA-Z0-9_-]+$"))),
            _ => Choices.FirstOrDefault(d => d.Code == code)?.Options.Contains(value) == true
        };
    }
    internal static string Initial(IConfiguration cfg, string code)
    {
        if (Numbers.Any(d => d.Code == code)) return Number(cfg, code).ToString(CultureInfo.InvariantCulture);
        var d = Choices.Single(x => x.Code == code);
        var value = d.Path == null ? d.InitialValue : cfg[d.Path]?.Trim() ?? d.InitialValue;
        if (!Accepts(code, value)) throw new InvalidOperationException("Invalid " + d.Path);
        return value;
    }
    internal static void Describe(Parameter row, IConfiguration cfg)
    {
        if (!row.BuiltIn) return;
        row.BuiltInValue = Initial(cfg, row.Code);
        row.AllowedValues = Choices.FirstOrDefault(d => d.Code == row.Code)?.Options ?? [];
        if (Numbers.FirstOrDefault(d => d.Code == row.Code) is { } number)
            (row.MinValue, row.MaxValue) = (number.Min, number.Max);
    }
    /// <summary>读取已校验的整数初值，已保存的租户值和全局值优先。</summary>
    public static int Number(IConfiguration cfg, string code, string? stored = null, string? local = null)
    {
        var d = Numbers.Single(x => x.Code == code);
        return Parse(d, local) ?? Parse(d, stored) ?? (d.Key == null ? d.InitialValue :
            cfg.SeedNumber("ParameterSeed:" + d.Key, d.InitialValue, d.Min, d.Max));
    }

    private static void AddChoice(Store db, IConfiguration cfg, Choice d) =>
        db.Add(new Parameter { Id = SeedId.For<Parameter>(d.Code), Code = d.Code, Name = d.Name,
            GroupCode = d.Code.StartsWith("auth.") ? "security" : d.Code.Split('.')[0],
            ValueType = "STRING", DefaultValue = Initial(cfg, d.Code), IsTenantOverridable = d.Tenant, IsSecret = d.Secret, BuiltIn = true });

    /// <summary>内置验证码模式，用于开户及参数升级。</summary>
    public static string InitialCaptchaMode => Choices.Single(c => c.Code == "captcha.mode").InitialValue;

    /// <summary>补齐缺失的内置系统参数，保留已有全局和租户设置。</summary>
    public static void Apply(Store db, IConfiguration cfg)
    {
        var codes = db.Rows<Parameter>().Select(p => p.Code).ToList().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var d in Choices.Where(x => !codes.Contains(x.Code)))
            AddChoice(db, cfg, d);
        foreach (var d in Numbers.Where(x => !codes.Contains(x.Code)))
            db.Add(new Parameter { Id = SeedId.For<Parameter>(d.Code), Code = d.Code, Name = d.Name, GroupCode = d.Group, ValueType = "NUMBER",
                DefaultValue = Number(cfg, d.Code).ToString(CultureInfo.InvariantCulture),
                IsTenantOverridable = d.Tenant, BuiltIn = true });
    }
}
