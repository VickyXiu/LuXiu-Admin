using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using LuXiu.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

public partial class ApiTests
{
    // 只替换 HTTP 最后一跳，真实 SDK 负责端点寻址、序列化和请求签名。
    private sealed class ObjectEndpoint : HttpMessageHandler
    {
        internal readonly string Access = Guid.NewGuid().ToString("N");
        internal readonly string Secret = Guid.NewGuid().ToString("N");
        internal readonly ConcurrentDictionary<string, byte[]> Content = new();
        internal readonly ConcurrentQueue<(string Method, string Host, string Path)> Requests = new();
        internal bool Deny;
        internal bool MissingBucket;
        internal bool RejectDeleteOnce;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var path = Uri.UnescapeDataString(uri.AbsolutePath);
            Requests.Enqueue((request.Method.Method, uri.Host, path));
            var auth = request.Headers.GetValues("Authorization").Single();
            Assert.StartsWith("AWS4-HMAC-SHA256 ", auth);
            Assert.Contains("/eu-west-2/s3/aws4_request", auth);
            Assert.Contains("Signature=", auth);
            Assert.DoesNotContain(Secret, auth);
            Assert.True(request.Headers.Contains("x-amz-date"));
            if (Deny || !auth.Contains("Credential=" + Access + "/"))
                return new(HttpStatusCode.Forbidden);
            if (MissingBucket) return new(HttpStatusCode.NotFound);
            var key = uri.Host + path;
            switch (request.Method.Method)
            {
                case "HEAD" when path is "/" or "/department" or "/department/": return new(HttpStatusCode.OK);
                case "PUT":
                    Assert.NotNull(request.Content);
                    var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken);
                    Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), request.Headers.GetValues("x-amz-content-sha256").Single());
                    Content[key] = bytes;
                    return new(HttpStatusCode.OK);
                case "GET":
                case "HEAD":
                    return Content.TryGetValue(key, out var body)
                        ? new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                        : new(HttpStatusCode.NotFound);
                case "DELETE":
                    if (RejectDeleteOnce)
                    {
                        RejectDeleteOnce = false;
                        return new(HttpStatusCode.Forbidden);
                    }
                    Content.TryRemove(key, out _);
                    return new(HttpStatusCode.NoContent);
                default: throw new InvalidOperationException(request.Method.Method);
            }
        }
    }

    private static Host ObjectHost(ObjectEndpoint endpoint) => new()
    {
        TestServices = services => services.AddHttpClient(S3ObjectService.ClientName).ConfigurePrimaryHttpMessageHandler(() => endpoint)
    };

    [Theory]
    [InlineData("S3", 1, false)]
    [InlineData("OSS", 2, false)]
    [InlineData("MINIO", 2, true)]
    [InlineData("TENCENT_COS", 1, false)]
    public async Task CloudObjectsUseTenantKeysAndOriginalProviderThroughPreviewRestoreAndPurge(string provider, int kind, bool pathStyle)
    {
        using var endpoint = new ObjectEndpoint();
        using var isolated = ObjectHost(endpoint);
        var system = new ApiTests(isolated);
        using var client = system.api;
        await system.Login();
        var tenant = Id(await system.CreateTenant(kind));
        await system.Switch(tenant);
        var original = Id((await system.Call("storage-configs"))["items"]![0]!);
        var config = await system.Call("storage-configs", new
        {
            name = "Documents", code = "docs", provider, pathStyle, status = 1, isDefault = true,
            basePath = "资料/运营", bucket = "department", region = "eu-west-2",
            endpoint = "https://objects.example.org", accessKey = endpoint.Access, secretKey = endpoint.Secret
        }, 201);
        string storage = "storage-configs/" + Id(config);
        var probe = await system.Call(storage + "/test", method: "POST");
        Assert.True(probe["reachable"]!.GetValue<bool>());
        Assert.Equal("HEAD", Assert.Single(endpoint.Requests).Method);
        Assert.DoesNotContain(endpoint.Access, probe.ToString());
        Assert.DoesNotContain(endpoint.Secret, config.ToString());
        var data = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("会议文件\r\n", 7200)));
        var file = await system.UploadForm("files/upload", data, "plan.txt", "bizType", "office", 201);
        var path = "files/" + Id(file);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(data)), file["sha256"]!.ToString());
        var stored = Assert.Single(endpoint.Content);
        Assert.Equal(data, stored.Value);
        Assert.StartsWith((pathStyle ? "objects.example.org/department/" : "department.objects.example.org/") +
            tenant + "/资料/运营/", stored.Key);
        Assert.False(Directory.Exists(Path.Combine(isolated.Root, "files", tenant, "资料")));
        await system.Call("storage-configs/" + original + "/default", method: "PUT");
        // 允许等价端点与前缀更新。已上传的文件仍在原桶的原始对象键下读取。
        object Edit(string bucket) => new
        {
            name = "Documents", code = "docs", provider, pathStyle, status = 1, isDefault = false,
            basePath = "归档", bucket, region = "eu-west-2", endpoint = "https://OBJECTS.example.org/",
            accessKey = "******", secretKey = "******"
        };
        await system.Call(storage, Edit("department"), method: "PUT");
        await system.Call(storage, Edit("moved"), status: 409, method: "PUT");
        await system.Call(storage, status: 409, method: "DELETE");
        Assert.Equal(data, await client.GetByteArrayAsync(path + "/download"));
        using (var inline = await client.GetAsync(path + "/preview"))
        {
            Assert.Equal(HttpStatusCode.OK, inline.StatusCode);
            Assert.Equal("inline", inline.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal(data, await inline.Content.ReadAsByteArrayAsync());
        }
        await system.Call(path, method: "DELETE");
        await system.Call(path + "/download", status: 404);
        Assert.Single(endpoint.Content);
        endpoint.Content.Clear();
        await system.Call(path + "/restore", status: 404, method: "POST");
        endpoint.Content[stored.Key] = data;
        await system.Call(path + "/restore", method: "POST");
        Assert.Equal(data, await client.GetByteArrayAsync(path + "/download"));
        await system.Call(path, method: "DELETE");
        if (provider == "MINIO") endpoint.RejectDeleteOnce = true;
        await system.Call(path + "/purge", method: "DELETE");
        await isolated.Services.GetRequiredService<EventPump>().DrainAsync();
        Assert.Empty(endpoint.Content);
        Assert.Equal(provider == "MINIO" ? 2 : 1, endpoint.Requests.Count(r => r.Method == "DELETE"));
        await system.Call(storage, method: "DELETE");
    }

    [Fact]
    public async Task CloudConnectionAndWritesRejectMissingCredentialsDeniedRequestsAndMissingBuckets()
    {
        using var endpoint = new ObjectEndpoint();
        using var isolated = ObjectHost(endpoint);
        var system = new ApiTests(isolated);
        using var client = system.api;
        await system.Login();
        object Config(string? access, string? secret, string url = "http://127.0.0.1:9000", string bucket = "department") => new
        {
            name = "Company files", code = "central", provider = "MINIO", pathStyle = true, status = 1, isDefault = true,
            bucket, region = "eu-west-2", endpoint = url, accessKey = access, secretKey = secret
        };
        var storage = "storage-configs/" + Id(await system.Call("storage-configs", Config(null, null), 201));
        async Task Unavailable()
        {
            var result = await system.Call(storage + "/test", method: "POST");
            Assert.False(result["reachable"]!.GetValue<bool>());
            Assert.DoesNotContain(endpoint.Access, result.ToString());
            Assert.DoesNotContain(endpoint.Secret, result.ToString());
        }
        await Unavailable();
        Assert.Empty(endpoint.Requests);
        await system.Call(storage, Config(Guid.NewGuid().ToString("N"), endpoint.Secret), method: "PUT");
        await Unavailable();
        Assert.Single(endpoint.Requests);
        await system.Call(storage, Config(endpoint.Access, endpoint.Secret), method: "PUT");
        await system.Call(storage, Config("******", "******", "https://another.example.org"), 400, "PUT");
        await system.Call(storage, Config(endpoint.Access, endpoint.Secret, bucket: "reports?prefix=other"), 400, "PUT");
        Assert.Single(endpoint.Requests);
        endpoint.MissingBucket = true;
        await Unavailable();
        var missing = await system.UploadForm("files/upload", [1, 2, 3], "agenda.txt", "bizType", "meeting", 503);
        Assert.Equal(ErrorCodes.StorageUnavailable, missing["code"]!.ToString());
        endpoint.MissingBucket = false;
        endpoint.Deny = true;
        await Unavailable();
        var failure = await system.UploadForm("files/upload", [1, 2, 3], "agenda.txt", "bizType", "meeting", 503);
        Assert.Equal(ErrorCodes.StorageUnavailable, failure["code"]!.ToString());
        Assert.Equal(0, Number(await system.Call("files?bizType=meeting"), "total"));
        Assert.Empty(endpoint.Content);
        endpoint.Deny = false;
        Assert.True((await system.Call(storage + "/test", method: "POST"))["reachable"]!.GetValue<bool>());
    }

    [Fact]
    public async Task CloudStreamingUsesSignedLoopbackHttpAndPurgeRollsBackWithTheFile()
    {
        // 保留 SDK 与实际 HttpClient 连接池，随机回环端口上只模拟桶服务，不启动 LuXiu 监听器。
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
        {
            ContentRootPath = Path.GetTempPath(), EnvironmentName = "Testing"
        });
        builder.WebHost.UseKestrelCore().ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        await using var bucket = builder.Build();
        var access = Guid.NewGuid().ToString("N");
        var secret = Guid.NewGuid().ToString("N");
        var body = Array.Empty<byte>();
        var deletes = 0;
        bucket.Run(async context =>
        {
            var request = context.Request;
            var response = context.Response;
            if (!request.Headers.Authorization.ToString().Contains("Credential=" + access + "/", StringComparison.Ordinal))
            {
                response.StatusCode = 403;
                return;
            }
            if (request.Method == "HEAD" && request.Path.Value!.TrimEnd('/') == "/documents") return;
            if (!request.Path.StartsWithSegments("/documents/0")) { response.StatusCode = 404; return; }
            switch (request.Method)
            {
                case "PUT":
                    using (var buffer = new MemoryStream())
                    {
                        await request.Body.CopyToAsync(buffer);
                        body = buffer.ToArray();
                    }
                    break;
                case "GET":
                    response.ContentLength = body.Length;
                    await response.Body.WriteAsync(body.AsMemory(0, 1024));
                    await response.Body.FlushAsync();
                    await response.Body.WriteAsync(body.AsMemory(1024));
                    break;
                case "DELETE":
                    Interlocked.Increment(ref deletes);
                    response.StatusCode = 204;
                    break;
                default: response.StatusCode = 405; break;
            }
        });
        await bucket.StartAsync();
        var address = new Uri(Assert.Single(bucket.Urls));
        try
        {
            using var isolated = new Host();
            var system = new ApiTests(isolated);
            using var client = system.api;
            await system.Login();
            var config = await system.Call("storage-configs", new
            {
                name = "Operations", code = "operations", provider = "MINIO",
                status = 1, isDefault = true, pathStyle = true, bucket = "documents",
                endpoint = address.GetLeftPart(UriPartial.Authority), accessKey = access, secretKey = secret
            }, 201);
            Assert.True((await system.Call("storage-configs/" + Id(config) + "/test", method: "POST"))["reachable"]!.GetValue<bool>());
            var data = Encoding.UTF8.GetBytes(new string('a', 220_000));
            var row = await system.UploadForm("files/upload", data, "agenda.txt", "bizType", "meeting", 201);
            var path = "files/" + Id(row);
            Assert.Equal(data, body);
            Assert.Equal(data, await client.GetByteArrayAsync(path + "/download"));
            Assert.Equal(data, await client.GetByteArrayAsync(path + "/preview"));
            body[2048] ^= 1;
            var failure = await system.Call(path + "/preview", status: 503);
            Assert.Equal(ErrorCodes.StorageUnavailable, failure["code"]!.ToString());
            body[2048] ^= 1;

            await system.Call(path, method: "DELETE");
            using var scope = isolated.Services.CreateScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<Database>();
            services.GetRequiredService<Access>().Load(db.Main.Rows<User>().First(u => u.AccountType == 999), db.Workspace(Store.System));
            var files = services.GetRequiredService<FileService>();
            var id = long.Parse(Id(row));
            var error = Assert.Throws<InvalidOperationException>(() => db.Context.Atomic<bool>(() =>
            {
                Assert.Equal(1, files.Purge([id]));
                throw new InvalidOperationException("rollback");
            }));
            Assert.Equal("rollback", error.Message);
            var pump = services.GetRequiredService<EventPump>();
            await pump.DrainAsync();
            Assert.Equal(0, Volatile.Read(ref deletes));
            Assert.NotNull(db.Context.Get<FileObject>(id).TrashedAt);
            await system.Call(path + "/purge", method: "DELETE");
            await pump.DrainAsync();
            Assert.Equal(1, Volatile.Read(ref deletes));
        }
        finally
        {
            await bucket.StopAsync();
        }
        Assert.DoesNotContain(System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners(),
            endpoint => endpoint.Port == address.Port && endpoint.Address.Equals(IPAddress.Loopback));
    }
}
