using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SignedGatewayEnforcesScopesWindowAndAudit(int isolation)
    {
        await Login();
        var tenantId = Id(await CreateTenant(isolation));
        await Switch(tenantId);
        var input = new { status = 1, name = "业务协作", allowedScopes = new[] { "orgs.read", "notices.write" }, rateLimitPerMin = 3 };
        var app = await Call("open-api/apps", input, 201);
        var key = app["appKey"]!.ToString();
        var secret = app["appSecret"]!.ToString();
        using var client = host.CreateClient();
        async Task<JsonNode> Signed(string endpoint, int status, string? body = null, string? nonce = null,
            int offset = 0, bool invalid = false)
        {
            var method = body == null ? "GET" : "POST";
            var path = "/api/v1/open/" + endpoint;
            var time = DateTimeOffset.UtcNow.AddSeconds(offset).ToUnixTimeSeconds().ToString();
            nonce ??= Guid.NewGuid().ToString("N");
            var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body ?? "")));
            var canonical = $"{method}\n{path}\n{time}\n{nonce}\n{digest}";
            var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical));
            using var req = new HttpRequestMessage(new HttpMethod(method), path);
            if (body != null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
            req.Headers.Add("X-App-Key", key);
            req.Headers.Add("X-Timestamp", time);
            req.Headers.Add("X-Nonce", nonce);
            req.Headers.Add("X-Signature", invalid ? "invalid" : Convert.ToHexStringLower(signature));
            using var res = await client.SendAsync(req);
            var result = JsonNode.Parse(await res.Content.ReadAsStringAsync())!;
            Assert.True((int)res.StatusCode == status, $"{res.StatusCode} {result["code"]}");
            if (status == 429)
            {
                Assert.True(res.Headers.RetryAfter?.Delta > TimeSpan.Zero);
                Assert.Equal("3", res.Headers.GetValues("RateLimit-Limit").Single());
                Assert.Equal("0", res.Headers.GetValues("RateLimit-Remaining").Single());
                Assert.True(int.Parse(res.Headers.GetValues("RateLimit-Reset").Single()) >= 1);
            }
            return result;
        }
        await Signed("orgs", 401, offset: -310);
        await Signed("orgs", 401, invalid: true);
        await Signed("orgs?page=1&keyword=ab", 200, nonce: "request-1");
        await Signed("orgs", 401, nonce: "request-1");
        await Signed("users", 403);
        var created = await Signed("notices", 201, """{"title":"安排","content":"会议通知","noticeType":"ADMIN","priority":"NORMAL","audienceType":"ALL"}""");
        Assert.Equal("OPEN_API", created["data"]!["createdByType"]!.ToString());
        Assert.Equal(Id(app), created["data"]!["createdBy"]!.ToString());
        Assert.Equal("OPEN_API_RATE_LIMITED", (await Signed("orgs", 429))["code"]!.ToString());
        var resource = "open-api/apps/" + Id(app);
        async Task Configure(int status, DateTime? expireTime = null) =>
            await Call(resource, new { input.name, status, expireTime, allowedScopes = new[] { "users.read" },
                rateLimitPerMin = 100 }, method: "PUT");
        await Configure(2);
        await Signed("users", 403);
        await Configure(1, DateTime.UtcNow.AddMinutes(-5));
        await Signed("users", 403);
        await Configure(1);
        var people = (await Signed("users", 200))["data"]!["items"]!.AsArray();
        Assert.Single(people);
        Assert.Null(people[0]!["phone"]);
        Assert.Null(people[0]!["email"]);
        await Call(resource + "/rotate-secret?graceMinutes=0", method: "POST");
        await Signed("orgs", 401);
        var trail = await Call("audit/correlations/" + created["traceId"]);
        Assert.Equal(key, trail["calls"]![0]!["appKey"]!.ToString());
        Assert.Equal("201", trail["calls"]![0]!["statusCode"]!.ToString());
        Assert.Single(trail["logs"]!.AsArray());
    }
}
