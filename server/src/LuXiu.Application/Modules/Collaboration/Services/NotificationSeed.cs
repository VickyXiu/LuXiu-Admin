namespace LuXiu.Application;

/// <summary>只初始化和复制双语模板，投递规则由各租户自行配置。</summary>
public sealed class NotificationSeed : IModuleSeed
{
    /// <inheritdoc/>
    public void Apply(Store main)
    {
        var templates = main.Rows<NotificationTemplate>().ToList().Select(x => (x.BusinessType, x.Channel, x.Language)).ToHashSet();
        foreach (var kind in NotificationPolicy.Types)
        {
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
        snapshot.Copy<NotificationTemplate>();
    }
}
