using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http.Features;

/// <summary>在模型绑定前核验原始签名请求，并按请求追踪标识记录开放调用。</summary>
public sealed class SignatureGateway(RequestDelegate next)
{
    private const int MaxBody = 1024 * 1024;

    /// <summary>已注册的开放网关端点仅接受应用签名。</summary>
    public async Task InvokeAsync(HttpContext context, SignatureAuthService auth, OpenExecutionService execution, IConfiguration cfg)
    {
        var request = context.Request;
        var scope = context.GetEndpoint()?.Metadata.GetMetadata<OpenScopeAttribute>();
        if (scope == null)
        {
            if (request.Path.StartsWithSegments("/api/v1/open")) throw Fault.Missing();
            await next(context);
            return;
        }
        var start = Stopwatch.GetTimestamp();
        var log = new OpenApiCallLog { CalledAt = DateTime.UtcNow, HttpMethod = request.Method,
            Endpoint = OpenCatalogSeed.All.Single(e => e.Code == scope.Code).Path, Scope = scope.Code,
            TraceId = Errors.Trace(context), Ip = context.Connection.RemoteIpAddress?.ToString() ?? "" };
        var signed = false;
        try
        {
            var limit = request.HasFormContentType ? HostConfiguration.Bytes(cfg, "Multipart:MaxRequestSize") : MaxBody;
            if (request.ContentLength > limit) throw new Fault(ErrorCodes.OpenSize);
            request.EnableBuffering();
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[16384];
            int size = 0, length;
            while ((length = await request.Body.ReadAsync(buffer, context.RequestAborted)) > 0)
            {
                size += length;
                if (size > limit) throw new Fault(ErrorCodes.OpenSize);
                digest.AppendData(buffer, 0, length);
            }
            request.Body.Position = 0;
            var target = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
            if (string.IsNullOrEmpty(target)) target = request.PathBase + request.Path + request.QueryString;
            string Header(string name) => request.Headers[name].ToString();
            var hash = digest.GetHashAndReset();
            await auth.VerifyAsync(Header("X-App-Key"), request.Method, target, Header("X-Timestamp"), Header("X-Nonce"),
                hash, Header("X-Signature"), scope.Code, Header("X-Key-Id"), context.RequestAborted);
            signed = true;
            log.VerifyMs = (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (auth.Application!.Grants.FirstOrDefault(g => g.Code == scope.Code)?.TenantIds is { } ids &&
                request.RouteValues.TryGetValue("id", out var raw) &&
                (!long.TryParse(raw?.ToString(), out var targetId) || !ids.Contains(targetId)))
                throw Fault.Denied();
            if (auth.Policy?.RecordMode == "SUMMARY")
                log.RequestSummary = JsonSerializer.Serialize(new { route = auth.Endpoint.Path, method = request.Method,
                    bytes = size, queryKeys = request.Query.Count, mode = auth.Endpoint.Payload });
            if (auth.Endpoint.Payload is "READ" or "BINARY")
            {
                await next(context);
                return;
            }
            var key = Header("Idempotency-Key");
            // 已上线的公告创建接口兼容旧客户端，显式提供幂等键时才允许跨随机数复用。
            if (key == "" && scope.Code == "notices.write")
                key = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Header("X-Nonce"))));
            var cached = execution.Begin(key, target, hash, log);
            var response = context.Response;
            if (cached != null)
            {
                response.StatusCode = log.StatusCode;
                response.ContentType = "application/json; charset=utf-8";
                response.Headers.CacheControl = "no-store";
                response.Headers["Idempotency-Replayed"] = "true";
                await response.Body.WriteAsync(cached, context.RequestAborted);
                return;
            }
            var destination = response.Body;
            using var buffered = new MemoryStream();
            try
            {
                response.Body = buffered;
                await next(context);
                execution.Complete(response.StatusCode, buffered.ToArray());
            }
            finally { response.Body = destination; }
            buffered.Position = 0;
            await buffered.CopyToAsync(destination, context.RequestAborted);
        }
        catch (Exception ex)
        {
            var fault = Errors.Convert(ex);
            log.StatusCode = fault.Status;
            log.ErrorCode = fault.Code;
            if (signed) execution.Complete(fault.Status, null);
            throw;
        }
        finally
        {
            if (log.StatusCode == 0) log.StatusCode = context.Response.StatusCode;
            log.DurationMs = (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            log.VerifyMs ??= log.DurationMs;
            execution.Log(log);
        }
    }
}
