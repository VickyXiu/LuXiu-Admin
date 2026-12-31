using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

/// <summary>独立于签名随机数的业务幂等记录。只复用同一授权版本下的成功结果。</summary>
public sealed class OpenExecutionService(SignatureAuthService auth, OpenPolicyService governance, IDataProtectionProvider protection,
    IDistributedLock locks, TimeProvider clock)
{
    private Store Store => auth.Store!;
    private OpenApiApp App => auth.Application!;
    private OpenDefaults? limits;
    private OpenRequest? record;
    private bool ownsAttempt;
    private long[] items = [];
    private int? resultBytes;
    private long? resourceId;
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private IDataProtector Cipher(OpenRequest row) => protection.CreateProtector("LuXiu.OpenResult.v1", App.AppKey, row.Fingerprint);

    /// <summary>写入请求领取一次执行权；返回需要复用的 JSON 结果。</summary>
    public byte[]? Begin(string key, string target, byte[] digest, OpenApiCallLog log)
    {
        if (!Regex.IsMatch(key, @"\A[a-zA-Z0-9._:-]{8,128}\z"))
            throw new Fault(ErrorCodes.OpenIdempotencyRequired);
        limits = governance.Defaults();
        var fingerprint = Hash(key);
        var identity = Hash($"{auth.Endpoint.Code}\n{target}\n{App.Version}\n{Convert.ToHexString(digest)}");
        using var lease = locks.TryAcquire($"request:{App.Id}:{fingerprint}") ?? throw new Fault(ErrorCodes.OpenRequestConflict);
        var appId = App.Id;
        var now = clock.GetUtcNow().UtcDateTime;
        record = Store.Rows<OpenRequest>().First(x => x.AppId == appId && x.Fingerprint == fingerprint);
        if (record == null)
        {
            record = Store.Add(new OpenRequest { AppId = appId, Fingerprint = fingerprint, Digest = identity,
                Attempts = 1, ExpiresAt = now.AddMinutes(limits.IdempotencyMinutes), State = "RUNNING" });
        }
        else
        {
            log.RequestId = record.Id;
            log.Attempt = record.Attempts;
            if (record.State == "RUNNING" && record.ExpiresAt > now) throw new Fault(ErrorCodes.OpenRequestConflict);
            if (record.ExpiresAt <= now)
            {
                record.Fingerprint = Hash(Guid.NewGuid().ToString("N"));
                record.Result = "";
                record = Store.Atomic(() =>
                {
                    Store.Save(record, record.Version);
                    return Store.Add(new OpenRequest { AppId = appId, Fingerprint = fingerprint, Digest = identity,
                        Attempts = 1, ExpiresAt = now.AddMinutes(limits.IdempotencyMinutes), State = "RUNNING" });
                });
            }
            else
            {
                if (record.Digest != identity || record.State == "ISSUED") throw new Fault(ErrorCodes.OpenRequestConflict);
                if (record.State == "DONE")
                {
                    var cached = Cipher(record).Unprotect(Convert.FromBase64String(record.Result));
                    if (auth.Endpoint.Code == "tenant.employee.batch-transfer")
                    {
                        var original = Store.Rows<OpenApiCallLog>().First(c => c.RequestId == record.Id && c.AppId == appId &&
                            c.Reused == false && c.StatusCode < 400);
                        if (original != null) items = Store.Rows<OpenCallItem>().Where(i => i.CallId == original.Id)
                            .OrderBy(i => i.ItemNo).Select(i => i.ResourceId).ToList().ToArray();
                    }
                    log.Reused = true;
                    log.StatusCode = record.StatusCode;
                    return cached;
                }
                if (record.Attempts > limits.RetryLimit) throw new Fault(ErrorCodes.OpenRetryLimit);
                record.Attempts++;
                record.State = "RUNNING";
                Store.Save(record, record.Version);
            }
        }
        log.RequestId = record.Id;
        log.Attempt = record.Attempts;
        log.Reused = false;
        ownsAttempt = true;
        return null;
    }

    /// <summary>在业务执行前限制批量条数。</summary>
    public void Batch(long[]? ids)
    {
        if (ids == null || ids.Length == 0 || ids.Length > (limits ??= governance.Defaults()).BatchLimit)
            throw new Fault(ErrorCodes.OpenBatchLimit);
        items = ids;
    }

    /// <summary>禁止再次发放一次性初始密码，其他结果只持久化密文。</summary>
    public void Complete(int status, byte[]? body)
    {
        if (!ownsAttempt || record == null) return;
        if (body is { Length: > 0 } && auth.Policy?.RecordMode == "SUMMARY")
        {
            resultBytes = body.Length;
            // 只记录业务响应中的数字资源编号，绝不持久化明文正文或一次性口令。
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("id", out var id) && long.TryParse(id.ToString(), out var value)) resourceId = value;
        }
        record.StatusCode = status;
        record.State = status >= 400 ? "FAILED" : auth.Endpoint.Payload == "ISSUE" || body == null ? "ISSUED" : "DONE";
        if (record.State == "DONE") record.Result = Convert.ToBase64String(Cipher(record).Protect(body!));
        Store.Save(record, record.Version);
        ownsAttempt = false;
    }

    /// <summary>调用及批次明细在同一租户库提交。</summary>
    public void Log(OpenApiCallLog log)
    {
        if (auth.Application == null || auth.Store == null) return;
        log.AppId = App.Id;
        log.AppKey = App.AppKey;
        log.KeyId = auth.KeyId;
        log.BatchCount = items.Length;
        if (auth.Policy?.RecordMode == "SUMMARY")
            log.ResponseSummary = JsonSerializer.Serialize(new { log.StatusCode, log.ErrorCode, log.BatchCount, log.Reused, resultBytes, resourceId = resourceId?.ToString() }, JsonSerializerOptions.Web);
        Store.Atomic(() =>
        {
            Store.Add(log);
            Store.AddRange(items.Select((item, i) => new OpenCallItem
            {
                CallId = log.Id, ResourceId = item, ItemNo = i + 1, StatusCode = log.StatusCode, ErrorCode = log.ErrorCode ?? ""
            }));
            return true;
        });
    }
}
