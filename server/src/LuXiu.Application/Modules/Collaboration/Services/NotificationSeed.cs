namespace LuXiu.Application;

/// <summary>平台通知规则及双语模板。开户复制时不转移 Webhook 密钥。</summary>
public sealed class NotificationSeed(IConfiguration cfg) : IModuleSeed
{
    /// <inheritdoc/>
    public void Apply(Store main)
    {
        var rules = main.Rows<NotificationRule>().ToList().Select(r => r.BusinessType).ToHashSet();
        var templates = main.Rows<NotificationTemplate>().ToList().Select(x => (x.BusinessType, x.Channel, x.Language)).ToHashSet();
        foreach (var kind in NotificationPolicy.Types)
        {
            if (!rules.Contains(kind)) main.Add(NotificationRules.Initial(cfg, Store.Platform, kind));
            foreach (var channel in new[] { "INBOX", "EMAIL" })
            foreach (var language in new[] { "zh-CN", "en-US" })
            {
                if (templates.Contains((kind, channel, language))) continue;
                var view = NotificationText.View(kind, channel, language, null);
                main.Add(new NotificationTemplate { BusinessType = kind, Channel = channel, Language = language,
                    TitleTemplate = view.TitleTemplate, BodyTemplate = view.BodyTemplate, Enabled = true });
            }
        }
    }

    /// <inheritdoc/>
    public void CopyTo(TenantSnapshot snapshot)
    {
        snapshot.Copy<NotificationRule>(r => { r.EncryptedWebhook = ""; r.WebhookEnabled = false; });
        snapshot.Copy<NotificationTemplate>();
    }
}
