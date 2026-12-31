using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.WebUtilities;
using System.Net;
using System.Security.Cryptography;

namespace LuXiu.Core;

/// <summary>所有 S3 兼容端点共用 SDK 签名、连接池和超时控制。客户端绝不读取宿主的环境凭证。</summary>
public sealed class S3Objects(SecretValues secrets, IHttpClientFactory clients)
{
    internal const string ClientName = "object-storage";

    /// <summary>由 ASP.NET 管理处理器池，禁止跨端点重定向、Cookie 与记录带签名的请求。</summary>
    public static void Register(IServiceCollection services)
    {
        services.AddHttpClient(ClientName).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() =>
            new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<S3Objects>();
        services.SubscribeDelivery<RemoveStoredObject, RemoveStoredObjectHandler>();
    }

    private sealed class Transport(IHttpClientFactory clients) : Amazon.Runtime.HttpClientFactory
    {
        public override HttpClient CreateHttpClient(IClientConfig config) => clients.CreateClient(ClientName);
        public override bool UseSDKHttpClientCaching(IClientConfig config) => false;
        public override bool DisposeHttpClientsAfterUse(IClientConfig config) => true;
    }

    private AmazonS3Client Client(StorageConfig config)
    {
        if (!config.HasCredentials || config.Provider == "LOCAL" || !StorageRules.KnownProvider(config.Provider))
            throw new Fault(ErrorCodes.StorageUnavailable);
        var scope = $"{config.TenantId}:{config.Code}";
        var credentials = new BasicAWSCredentials(
            secrets.Reveal("storage:access:" + scope, config.AccessKey),
            secrets.Reveal("storage:secret:" + scope, config.SecretKey));
        var options = new AmazonS3Config
        {
            ServiceURL = StorageRules.Endpoint(config.Endpoint).GetLeftPart(UriPartial.Authority),
            ForcePathStyle = config.PathStyle,
            HttpClientFactory = new Transport(clients),
            AllowAutoRedirect = false,
            // 部分兼容端点不支持 aws-chunked 及尾随校验头。仍由 SDK 对请求正文做完整签名。
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED
        };
        if (config.Region.Length > 0) options.AuthenticationRegion = config.Region;
        return new AmazonS3Client(credentials, options);
    }

    private async Task<T> Request<T>(StorageConfig config, Func<AmazonS3Client, Task<T>> action, CancellationToken token, bool objectRequest = false)
    {
        try
        {
            using var client = Client(config);
            return await action(client).ConfigureAwait(false);
        }
        catch (AmazonS3Exception e) when (objectRequest && e.StatusCode == HttpStatusCode.NotFound && e.ErrorCode != "NoSuchBucket")
        {
            throw Fault.Missing();
        }
        catch (Exception e) when (!token.IsCancellationRequested && e is AmazonServiceException or AmazonClientException
            or HttpRequestException or IOException or OperationCanceledException or CryptographicException or ArgumentException)
        {
            // 不把云端原始错误、请求头或凭据放入业务异常和 CAP 的重试记录。
            throw new Fault(ErrorCodes.StorageUnavailable);
        }
    }

    internal Task Probe(StorageConfig config, CancellationToken token) =>
        Request(config, s3 => s3.HeadBucketAsync(new HeadBucketRequest { BucketName = config.Bucket }, token), token);

    internal Task Put(StorageConfig config, string key, Stream body, CancellationToken token) =>
        Request(config, s3 => s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = config.Bucket, Key = key, InputStream = body, AutoCloseStream = false,
            ContentType = "application/octet-stream", UseChunkEncoding = false
        }, token), token);

    internal async Task<Stream> Read(StorageConfig config, FileObject row, bool seek, CancellationToken token)
    {
        var result = await Request(config, s3 => s3.GetObjectAsync(config.Bucket, row.StoredKey, token), token, objectRequest: true);
        if (result.ContentLength != row.SizeBytes)
        {
            result.Dispose();
            throw new Fault(ErrorCodes.StorageUnavailable);
        }
        // 普通下载直接交给 MVC 逐块写出，FileStreamResult 负责关闭响应流。
        if (!seek) return result.ResponseStream;

        // 仅内容复验、签名和打印需要回读。限制回读上限，超出内存阈值由框架提供自动删除的临时缓冲。
        using (result)
        {
            var buffer = new FileBufferingReadStream(result.ResponseStream, 64 * 1024, row.SizeBytes, Path.GetTempPath);
            try
            {
                var digest = await SHA256.HashDataAsync(buffer, token);
                if (buffer.Length != row.SizeBytes || Convert.ToHexStringLower(digest) != row.Sha256)
                    throw new Fault(ErrorCodes.StorageUnavailable);
                buffer.Position = 0;
                return buffer;
            }
            catch (Exception error)
            {
                await buffer.DisposeAsync();
                if (!token.IsCancellationRequested && error is IOException or HttpRequestException or AmazonClientException)
                    throw new Fault(ErrorCodes.StorageUnavailable);
                throw;
            }
        }
    }

    internal Task CheckExists(StorageConfig config, string key, CancellationToken token) =>
        Request(config, s3 => s3.GetObjectMetadataAsync(config.Bucket, key, token), token, objectRequest: true);

    internal async Task Delete(StorageConfig config, string key, CancellationToken token)
    {
        try { await Request(config, s3 => s3.DeleteObjectAsync(config.Bucket, key, token), token, objectRequest: true); }
        catch (Fault e) when (e.Code == ErrorCodes.NotFound) { }
    }
}

/// <summary>回收站清空与 CAP 消息同事务提交，外部删除只携带本域文件编号。</summary>
internal sealed record RemoveStoredObject(long FileId) : IExternalDelivery;

internal sealed class RemoveStoredObjectHandler(S3Objects objects) : IExternalDeliveryHandler<RemoveStoredObject>
{
    public async Task Deliver(Store store, RemoveStoredObject request, CancellationToken stop)
    {
        var row = store.Rows<FileObject>().ClearFilter<ISoftDelete>()
            .First(f => f.TenantId == store.Owner && f.Id == request.FileId && f.IsDeleted);
        if (row == null) return;
        var config = store.Get<StorageConfig>(row.StorageConfigId);
        LocalFiles.CheckKey(store.Owner, row.StoredKey);
        await objects.Delete(config, row.StoredKey, stop);
        await store.Db.Deleteable<FileObject>().Where(f => f.TenantId == store.Owner && f.Id == row.Id && f.IsDeleted)
            .ExecuteCommandAsync(stop);
    }
}
