namespace LuXiu.Application;

/// <summary>每类通知包含站内和邮件两个渠道的中英文全局模板。</summary>
[SeedOrder(110)]
public sealed class NotificationTemplateSeed : ISqlSugarEntitySeedData<NotificationTemplate>
{
    /// <inheritdoc/>
    public IEnumerable<NotificationTemplate> HasData()
    {
        foreach (var kind in NotificationPolicy.Types)
        foreach (var channel in new[] { "INBOX", "EMAIL" })
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            var view = NotificationText.View(kind, channel, language, null);
            yield return new NotificationTemplate
            {
                Id = SeedId.For<NotificationTemplate>($"{kind}:{channel}:{language}"),
                BusinessType = kind, Channel = channel, Language = language,
                TitleTemplate = view.TitleTemplate, BodyTemplate = view.BodyTemplate, Enabled = true
            };
        }
    }
}
