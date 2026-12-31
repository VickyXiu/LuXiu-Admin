namespace LuXiu.Core;

/// <summary>投递账户确认链接。</summary>
public interface IAccountMail
{
    /// <summary>发送到指定收件人。</summary>
    Task<bool> Deliver(string address, string title, string path, CancellationToken ct);
}
