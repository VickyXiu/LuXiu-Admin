/// <summary>平台和企业各自的通知及邮件模板。</summary>
[Route("api/v1/notification-templates")]
public sealed class NotificationTemplatesController(NotificationTemplateService service, Access access) : Api
{
    private void Require(bool write)
    {
        if (write || !access.Permissions.Contains("settings.view")) access.Require("settings.manage");
    }

    /// <summary>按业务、渠道及语种查看模板及默认值。</summary>
    [HttpGet]
    public Result<NotificationTemplateView[]> List(string? language, string? channel, string? businessType)
    {
        Require(false);
        return Send(service.List(businessType, channel, language));
    }

    /// <summary>保存一条通知模板覆写。</summary>
    [HttpPut]
    public Result<NotificationTemplateView> Save(NotificationTemplateInput input)
    {
        Require(true);
        return Send(service.Save(input));
    }

    /// <summary>预览通知标题及正文，不触发投递。</summary>
    [HttpPost("preview")]
    public Result<RenderedNotification> Preview(NotificationPreviewInput input)
    {
        Require(false);
        return Send(service.Preview(input));
    }
}
