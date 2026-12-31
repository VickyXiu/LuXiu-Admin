namespace LuXiu.Application;

/// <summary>渠道适配器，成功返回真，外部错误不向调用方暴露配置。</summary>
public interface INotificationChannelSender
{
    /// <summary>渠道标识。</summary>
    string Channel { get; }
    /// <summary>按单个收件人投递。</summary>
    Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null);
}
