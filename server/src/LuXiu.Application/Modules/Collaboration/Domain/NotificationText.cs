using System.Net;
using System.Text.RegularExpressions;

namespace LuXiu.Application;

/// <summary>内置双语文案和单次占位符替换，不解释表达式或标记。</summary>
internal static partial class NotificationText
{
    [GeneratedRegex(@"\{\{\s*([a-zA-Z][a-zA-Z0-9]*)\s*\}\}", RegexOptions.NonBacktracking)]
    private static partial Regex Token();

    internal static NotificationTemplateView View(string kind, string channel, string language, NotificationTemplate? row)
    {
        bool en = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        var label = kind switch
        {
            "NOTICE_APPROVAL" => en ? "Approval required" : "公告待审批",
            "NOTICE_PUBLISH" => en ? "Announcement" : "公告发布",
            "NOTICE_RECEIPT" => en ? "Receipt required" : "公告待回执",
            "TENANT_EXPIRY" => en ? "Subscription expiry" : "租户到期提醒",
            "SYSTEM_ALERT" => en ? "Security alert" : "安全提醒",
            _ => throw new Fault(ErrorCodes.RuleTypeInvalid)
        };
        var title = label + " · " + (kind switch
        {
            "TENANT_EXPIRY" => "{{tenantName}}",
            "SYSTEM_ALERT" => "{{account}}",
            _ => "{{title}}"
        });
        var body = kind switch
        {
            "TENANT_EXPIRY" => en ? "{{tenantName}} expires at {{deadline}}." : "{{tenantName}} 将于 {{deadline}} 到期。",
            "SYSTEM_ALERT" => en ? "Account {{account}} was locked." : "账号 {{account}} 已锁定。",
            "NOTICE_APPROVAL" => en ? "Please review {{title}}." : "请审批公告《{{title}}》。",
            "NOTICE_RECEIPT" => en ? "Please acknowledge {{title}}." : "请阅读并确认公告《{{title}}》。",
            _ => en ? "Please check {{title}}." : "请查看公告《{{title}}》。"
        };
        if (channel == "EMAIL") body += "\n{{targetUrl}}";
        List<TemplateVariable> variables =
        [
            new("title", en ? "Source title" : "业务标题"),
            new("tenantName", en ? "Tenant name" : "租户名称"),
            new("account", kind == "SYSTEM_ALERT" ? (en ? "Locked account" : "被锁账号") : (en ? "Recipient account" : "收件人账号")),
            new("targetUrl", en ? "Destination" : "跳转地址")
        ];
        if (kind == "TENANT_EXPIRY") variables.Add(new("deadline", en ? "Expiry time (UTC)" : "到期时间（UTC）"));
        return new(kind, channel, language, row?.TitleTemplate ?? title, row?.BodyTemplate ?? body,
            row?.Enabled ?? true, row?.Remark ?? "", row?.Version ?? 0, row != null && (row.TitleTemplate != title || row.BodyTemplate != body || !row.Enabled || row.Remark != ""), variables.ToArray(), title, body)
        { Id = row?.Id, IsOverridden = row?.IsOverridden == true };
    }

    internal static void Validate(NotificationTemplateView view, string title, string body)
    {
        foreach (var part in new[] { title, body })
        {
            var plain = Token().Replace(part, m => view.Variables.Any(v => v.Name == m.Groups[1].Value)
                ? "" : throw new Fault(ErrorCodes.TemplateVariableInvalid));
            if (plain.Contains("{{") || plain.Contains("}}")) throw new Fault(ErrorCodes.TemplateVariableInvalid);
        }
    }

    internal static RenderedNotification Render(NotificationTemplateView view, IReadOnlyDictionary<string, string> values)
    {
        string Fill(string text, int limit)
        {
            var result = Token().Replace(text, m => values.GetValueOrDefault(m.Groups[1].Value) ?? "");
            if (result.Length <= limit) return result;
            return result[..(char.IsHighSurrogate(result[limit - 1]) ? limit - 1 : limit)];
        }
        var title = Fill(view.Enabled ? view.TitleTemplate : view.DefaultTitleTemplate, 200).ReplaceLineEndings(" ");
        var body = Fill(view.Enabled ? view.BodyTemplate : view.DefaultBodyTemplate, 2000);
        return new(title, view.Channel == "EMAIL" ? WebUtility.HtmlEncode(body).ReplaceLineEndings("<br>") : body);
    }
}
