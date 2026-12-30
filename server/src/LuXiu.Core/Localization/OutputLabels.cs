using System.Globalization;

namespace LuXiu.Core;

/// <summary>按当前租户和请求语言批量解析参数、导出及打印标签，不改变查询、筛选和聚合的原值。</summary>
public sealed class OutputLabels
{
    private static readonly Dictionary<string, string> Types = new()
    {
        ["status"] = "common_status", ["employeeStatus"] = "employee_status", ["dataScope"] = "data_scope", ["orgType"] = "org_type",
        ["noticeType"] = "notice_type", ["priority"] = "notice_priority", ["isDefault"] = "yes_no"
    };
    private readonly Dictionary<(string Type, string Value), string> labels = new();
    private readonly Lazy<Dictionary<string, string>> texts;
    internal bool English { get; }
    private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> BuiltIn = new(() =>
    {
        using var stream = typeof(LanguageSeed).Assembly.GetManifestResourceStream("InterfaceTexts.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!;
    });

    /// <summary>每次输出只加载一次涉及的字典及已发布词条。</summary>
    public OutputLabels(DictionaryService dictionaries, LanguageService languages, string language, IEnumerable<string>? fields)
    {
        English = RequestLanguage.IsEnglish(language);
        texts = new(() => languages.Read(language, draft: false).Texts);
        var codes = (fields ?? Types.Keys).Where(Types.ContainsKey).Select(key => Types[key]).Distinct().ToArray();
        if (codes.Length == 0) return;
        // 旧记录仍需展示已停用项的名称，表单下拉继续只获取已启用项。
        foreach (var (type, items) in dictionaries.Localized(language, codes, includeDisabled: true))
            foreach (var item in items) labels[(type, item.Value)] = item.Label;
    }

    internal string Text(string key)
    {
        if (texts.Value.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text)) return text;
        return BuiltIn.Value[English ? "en-US" : "zh-CN"].GetValueOrDefault(key, key);
    }

    /// <summary>只解析已声明的枚举字段，姓名、自由文本、统计值保持原样。</summary>
    public object Cell(string key, object value)
    {
        var code = value switch
        {
            int number when key is "status" or "dataScope" => number.ToString(CultureInfo.InvariantCulture),
            bool flag when key == "isDefault" => flag ? "1" : "2",
            string s => s,
            _ => null
        };
        if (string.IsNullOrEmpty(code)) return value;
        var option = (key, code) switch
        {
            ("status", "ENABLED") => "1",
            ("status", "DISABLED") => "2",
            _ => code
        };
        if (Types.TryGetValue(key, out var type) && labels.TryGetValue((type, option), out var label)) return label;
        var textKey = (key, code) switch
        {
            ("employeeStatus", "ACTIVE" or "PROBATION" or "RESIGNED") => "reports." + code.ToLowerInvariant(),
            ("status", "1" or "ENABLED") => "reports.enabled",
            ("status", "2" or "DISABLED") => "reports.disabled",
            ("state" or "status", _) => "status." + code,
            ("isDefault", _) => option == "1" ? "common.yes" : "common.no",
            ("tagType", _) => "dictionary.style." + code,
            _ => null
        };
        if (textKey == null) return value;
        var translated = Text(textKey);
        return translated == textKey ? value : translated;
    }

    internal string? LogType(string? value) => value switch
    {
        "LOGIN" => Text("audit.login.title"), "OPERATION" => Text("audit.operations.title"),
        "RUNTIME" => Text("audit.runtime.title"), _ => value
    };

    internal string Action(string value) => value switch
    {
        "LOGIN" => Text("identity.login.submit"), "LOGOUT" => Text("common.logout"),
        "CHANGE_TENANT" => Text("space.switch"), "REFRESH" => Text("common.refresh"),
        "CREATE" => Text("common.add"), "UPDATE" => Text("common.edit"), "DELETE" => Text("common.delete"),
        "SETSTATUS" => Text("common.status"), "SAVE" => Text("common.save"), "EXPORT" => Text("common.export"),
        "PUBLISH" => Text("common.publish"), "DETAIL" => Text("common.detail"),
        "PREVIEW" => Text("common.preview"), "UPLOAD" => Text("common.upload"), "DOWNLOAD" => Text("common.download"),
        "LDAPLOGIN" => "LDAP " + Text("identity.login.submit"), "OAUTHCALLBACK" => "OAuth " + Text("identity.login.submit"),
        _ => DirectoryAction(value)
    };

    private string DirectoryAction(string value)
    {
        var verb = value.StartsWith("ADD", StringComparison.Ordinal) ? "ADD" :
            value.StartsWith("EDIT", StringComparison.Ordinal) ? "EDIT" :
            value.StartsWith("DELETE", StringComparison.Ordinal) ? "DELETE" : null;
        if (verb == null) return value;
        var key = value[verb.Length..] switch
        {
            "USER" => "audit.userEntity", "ORG" => "audit.organizationEntity",
            "ROLE" => "audit.roleEntity", "POSITION" => "space.posName", _ => null
        };
        if (key == null) return value;
        var action = Text(verb switch { "ADD" => "common.add", "EDIT" => "common.edit", _ => "common.delete" });
        return action + (English ? " " : "") + Text(key);
    }

    internal object ParameterValue(Parameter row)
    {
        if (row.IsSecret) return "******";
        var value = row.DisplayValue;
        if (row.ValueType == "BOOLEAN" && bool.TryParse(value, out var on))
            return Text(on ? "parameters.on" : "parameters.off");
        return row.OptionLabels?.GetValueOrDefault(value) ?? value;
    }

    internal string ParameterOption(string code, string value)
    {
        if (code == "org.root_type")
        {
            if (labels.TryGetValue(("org_type", value), out var label)) return label;
            // 内置选项即使已从租户字典删除，也能显示原始双语名称。
            var option = Dictionaries.Groups.Single(g => g.Code == "org_type").Options.Single(o => o.Value == value);
            return English ? option.English : option.Label;
        }
        var key = (code, value) switch
        {
            ("auth.credential_delivery", "MANUAL") => "manualDelivery",
            ("auth.credential_delivery", "EMAIL") => "emailDelivery",
            ("auth.logout_mode", "CURRENT") => "current", ("auth.logout_mode", "ALL") => "all",
            ("auth.logout_mode", "BOTH") => "logoutBoth",
            ("auth.session_admin", "SELF") => "self", ("auth.session_admin", "ALL") => "revokeAll",
            ("auth.session_admin", "BOTH") => "revokeBoth",
            ("auth.session_limit_apply", "NEXT_LOGIN") => "nextLogin", ("auth.session_limit_apply", "IMMEDIATE") => "immediate",
            ("auth.session_time_apply", "NEW_ONLY") => "newOnly", ("auth.session_time_apply", "NEXT_REQUEST") => "nextRequest",
            ("auth.recovery_mode", "ADMIN") => "contactAdmin", ("auth.recovery_mode", "EMAIL") => "emailRecovery",
            ("auth.admin_grant_mode", "DEDICATED") => "dedicated", ("auth.admin_grant_mode", "PERSONAL_ALLOWED") => "personal",
            ("auth.dedicated_reset_mode", "SYSTEM") => "platformReset", ("auth.dedicated_reset_mode", "PERSONAL_ALLOWED") => "personalReset",
            ("auth.admin_demotion_mode", "RESTORE") => "restoreRoles", ("auth.admin_demotion_mode", "MANUAL") => "assignRoles",
            ("org.transfer_target_scope", "TENANT_ENABLED") => "allDepts", ("org.transfer_target_scope", "OPERATION_SCOPE") => "allowedDepts",
            ("org.merge_notice_audience", "KEEP") => "keepAudience",
            ("org.transfer_asset_owner" or "org.merge_asset_owner", "KEEP") => "keepOwner",
            ("org.transfer_asset_owner" or "org.merge_asset_owner" or "org.merge_notice_audience", "MOVE") => "moveOwner",
            ("notice.publish_mode", "DIRECT") => "publishDirect", ("notice.publish_mode", "APPROVAL") => "requireApproval",
            ("notice.receipt_mode", "AUTO") => "autoReceipt", ("notice.receipt_mode", "MANUAL") => "manualReceipt",
            ("notice.receipt_mode", "NONE") => "noReceipt",
            ("notice.audience_mode", "CURRENT_DEPT") => "currentDept", ("notice.audience_mode", "SNAPSHOT") => "audienceAtPublish",
            ("notice.missed_schedule", "AUTO") => "catchUp", ("notice.missed_schedule", "RECONFIRM") => "reconfirm",
            ("notice.attachment_source", "DIRECT") => "directUpload", ("notice.attachment_source", "LIBRARY") => "library",
            ("notice.attachment_source", "BOTH") => "bothSources",
            ("tenant.expiry_reminder_channel", "IN_APP") => "inApp", ("tenant.expiry_reminder_channel", "EMAIL") => "email",
            ("tenant.expiry_reminder_channel", "BOTH") => "bothChannels",
            ("mail.transport", "STARTTLS") => "startTls", ("mail.transport", "SMTPS") => "smtps",
            _ => null
        };
        if (key != null) return Text("parameters." + key);
        return (code, value) switch
        {
            ("notice.content_format", "HTML") => Text("notice.richText"),
            ("notice.content_format", "PLAIN") => Text("notice.plainText"),
            ("captcha.mode", "ALTCHA") => English ? "Offline verification (ALTCHA)" : "离线人机校验（ALTCHA）",
            ("captcha.mode", "ANIMATED") => English ? "Animated captcha" : "动态图形验证码",
            ("captcha.mode", "ARITHMETIC") => English ? "Arithmetic captcha" : "算术验证码",
            ("captcha.mode", "TURNSTILE") => "Cloudflare Turnstile",
            ("mail.mode", "CAPTURE") => English ? "Capture locally" : "本地捕获",
            ("mail.mode", "SMTP") => English ? "SMTP delivery" : "SMTP 投递",
            _ => value
        };
    }
}
