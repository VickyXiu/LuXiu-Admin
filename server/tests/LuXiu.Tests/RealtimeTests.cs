using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData("KICKED")]
    [InlineData("REPLAY")]
    [InlineData("PASSWORD_CHANGED")]
    [InlineData("DISABLED")]
    public async Task RealtimeReceivesCommittedCountsAndRevocation(string reason)
    {
        await Login();
        var tenantId = Id(await CreateTenant(2, host.Password));
        var admin = api.DefaultRequestHeaders.Authorization;
        var login = await Call("auth/login", new { account = "owner", tenantId, password = host.Password });
        Token(login);
        await ConfigureInbox("NOTICE_APPROVAL");
        using var peer = Environment.GetEnvironmentVariable("LUXIU_TEST_REDIS_PORT") != null
            // 两个 TestServer 共用进程级发号器，保留同一 SignalR 命名空间，分别持有测试租约。
            ? host.WithWebHostBuilder(b => b.UseSetting("SnowId:WorkerPrefix", "peer")) : null;
        var client = (peer ?? host).Server.CreateWebSocketClient();
        var wait = TimeSpan.FromSeconds(15);
        using var connectTimeout = new CancellationTokenSource(wait);
        using var socket = await client.ConnectAsync(
            new Uri("ws://localhost/hubs/realtime?access_token=" + login["accessToken"]), connectTimeout.Token);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, true, connectTimeout.Token);
        var messages = new List<JsonNode>();
        var pending = "";
        async Task<JsonNode> Next(string? target)
        {
            // 每个预期事件独立限时，建库和 HTTP 请求不占用等待时间，其他消息也不重置计时。
            using var timeout = new CancellationTokenSource(wait);
            while (true)
            {
                var item = messages.FirstOrDefault(m => m["target"]?.ToString() == target);
                if (item != null)
                {
                    messages.Remove(item);
                    return target == null ? item : item["arguments"]![0]!;
                }
                var buffer = new byte[4096];
                var result = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
                Assert.Equal(WebSocketMessageType.Text, result.MessageType);
                var frames = (pending + Encoding.UTF8.GetString(buffer, 0, result.Count)).Split('\u001e');
                pending = frames[^1];
                foreach (var frame in frames[..^1]) messages.Add(JsonNode.Parse(frame)!);
            }
        }
        Assert.Empty((await Next(null)).AsObject());
        await OverridePolicy("notice.publish_mode", "APPROVAL");
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Policy", content = "A" }, 201);
        Assert.Equal(tenantId, (await Next("pendingChanged"))["tenantId"]!.ToString());
        Assert.Equal(1, Number(await Next("notificationChanged"), "unreadCount"));
        await Call("notifications/read-all", method: "POST");
        Assert.Equal(0, Number(await Next("notificationChanged"), "unreadCount"));
        if (reason == "PASSWORD_CHANGED")
        {
            await Call("account/password", new { oldPassword = host.Password,
                newPassword = Guid.NewGuid().ToString("N") + "!Ab3" }, method: "PUT");
        }
        else if (reason == "DISABLED")
        {
            api.DefaultRequestHeaders.Authorization = admin;
            await Call("tenants/" + tenantId + "/status", new { status = 2, version = 0 }, method: "PUT");
        }
        else if (reason == "REPLAY")
        {
            var request = new { refreshToken = login["refreshToken"]!.ToString() };
            await Call("auth/refresh", request);
            await Call("auth/refresh", request, 401);
        }
        else
        {
            api.DefaultRequestHeaders.Authorization = admin;
            await Switch(tenantId);
            var target = Assert.Single((await Call("ops/online-users?tenantId=" + tenantId))["items"]!.AsArray())!;
            await Call($"ops/online-users/{target["sid"]}/kick", method: "POST");
        }
        Assert.Equal(reason, (await Next("forceLogout"))["reason"]!.ToString());
        using var closeTimeout = new CancellationTokenSource(wait);
        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", closeTimeout.Token);
    }
}
