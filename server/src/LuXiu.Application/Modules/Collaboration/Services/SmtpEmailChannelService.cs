using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using System.Net.Sockets;

namespace LuXiu.Application;

/// <summary>开发时将邮件保存为本地文件，部署时使用加密 SMTP 投递。</summary>
public sealed class SmtpEmailChannelService(IConfiguration config, RuntimeSettingService settings) : INotificationChannelSender, IAccountMail
{
    /// <summary>邮件渠道。</summary>
    async Task<bool> IAccountMail.Deliver(string address, string title, string path, CancellationToken ct) =>
        await SendAsync(new(), new User { Email = address }, title, path, ct);

    /// <summary>邮件渠道。</summary>
    public string Channel => "EMAIL";

    /// <summary>以同一封纯文本邮件进行本地捕获或外部投递。</summary>
    public async Task<bool> SendAsync(NotificationRule rule, User recipient, string title, string path, CancellationToken cancellation, string? body = null)
    {
        settings.Refresh();
        var mode = settings.Text("mail.mode");
        if (!MailboxAddress.TryParse(recipient.Email, out var to)) return false;
        var from = settings.Text("mail.from");
        if (mode == "CAPTURE" && string.IsNullOrWhiteSpace(from)) from = settings.Text("mail.capture_from");
        if (!MailboxAddress.TryParse(from, out var sender)) return false;
        using var message = new MimeMessage();
        message.From.Add(sender);
        message.To.Add(to);
        message.Subject = title.ReplaceLineEndings(" ");
        var origin = settings.Text("web.public_origin").TrimEnd('/');
        if (string.IsNullOrEmpty(origin) && path.Contains("?token=", StringComparison.Ordinal))
        {
            origin = config["Web:Origins"]?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()?.TrimEnd('/');
            if (mode != "CAPTURE" && (!Uri.TryCreate(origin, UriKind.Absolute, out var url)
                || url.Scheme != Uri.UriSchemeHttps && !url.IsLoopback)) return false;
        }
        message.Body = body == null
            ? new TextPart("plain") { Text = title + Environment.NewLine + origin + path }
            : new TextPart("html") { Text = body };
        if (mode == "CAPTURE")
        {
            var configured = settings.Text("mail.capture_folder");
            var folder = Directory.CreateDirectory(settings.TenantId != Store.System
                ? Path.Combine(StoragePaths.Root(config), "mail", settings.TenantId.ToString())
                : configured.Length == 0
                ? Path.Combine(StoragePaths.Root(config), "mail")
                : Path.GetFullPath(configured, AppContext.BaseDirectory));
            var file = Path.Combine(folder.FullName, Guid.NewGuid().ToString("N") + ".eml");
            try
            {
                await message.WriteToAsync(file + ".tmp", cancellation);
                File.Move(file + ".tmp", file);
                return true;
            }
            finally { File.Delete(file + ".tmp"); }
        }

        var host = settings.Text("mail.host");
        if (mode != "SMTP" || string.IsNullOrWhiteSpace(host)) return false;
        var port = settings.Number("mail.port");
        var tls = settings.Text("mail.transport") switch
        {
            "STARTTLS" => SecureSocketOptions.StartTls,
            "SMTPS" => SecureSocketOptions.SslOnConnect,
            _ => throw new InvalidOperationException("Unsupported mail.transport.")
        };
        using var connect = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        connect.CancelAfter(settings.Number("mail.connect_timeout_ms"));
        using var socket = new TcpClient();
        await socket.ConnectAsync(host, port, connect.Token);
        using var stream = new TimedStream(socket.Client, settings.Number("mail.read_timeout_ms"), settings.Number("mail.write_timeout_ms"));
        using var client = new SmtpClient();
        await client.ConnectAsync(stream, host, port, tls, connect.Token);
        if (!string.IsNullOrWhiteSpace(settings.Text("mail.username")))
            await client.AuthenticateAsync(settings.Text("mail.username")!, settings.Secret("mail.password"), cancellation);
        await client.SendAsync(new MailKit.SendRequest(message), cancellation);
        await client.DisconnectAsync(true, cancellation);
        return true;
    }

    // Socket 的同步超时不会限制异步读写。对每次网络操作单独计时，保留外部取消信号。
    private sealed class TimedStream(Socket socket, int readMs, int writeMs) : NetworkStream(socket)
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
            ReadAsync(buffer.AsMemory(offset, count), token).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
            timer.CancelAfter(readMs);
            return await base.ReadAsync(buffer, timer.Token);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
            WriteAsync(buffer.AsMemory(offset, count), token).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken token = default)
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
            timer.CancelAfter(writeMs);
            await base.WriteAsync(buffer, timer.Token);
        }
    }
}
