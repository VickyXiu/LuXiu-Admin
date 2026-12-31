using System.Diagnostics;
using System.Net;

namespace LuXiu.Core;

/// <summary>按任务节流读取高德区划，不转发含有请求地址或密钥的原始错误。</summary>
public sealed class AmapDistrictService(HttpClient client, IConfiguration cfg)
{
    private sealed record Response(string Status, string? Infocode, AmapDistrict[]? Districts);
    private long previous;

    internal async Task<AmapDistrict> Read(string code, int depth, string key, CancellationToken token)
    {
        var interval = cfg.Number("Amap:IntervalMs", 1, 60000);
        var url = $"/v3/config/district?keywords={code}&subdistrict={depth}&extensions=base&key={Uri.EscapeDataString(key)}";
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (previous != 0)
            {
                var wait = TimeSpan.FromMilliseconds(interval) - Stopwatch.GetElapsedTime(previous);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, token);
            }
            previous = Stopwatch.GetTimestamp();
            try
            {
                using var http = await client.GetAsync(url, token);
                if (http.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int)http.StatusCode >= 500)
                    throw new HttpRequestException();
                if (!http.IsSuccessStatusCode) throw new Fault(ErrorCodes.RegionAmapRejected);
                var body = JsonSerializer.Deserialize<Response>(await http.Content.ReadAsByteArrayAsync(token), JsonSerializerOptions.Web);
                if (body?.Infocode is "10019" or "10021") throw new HttpRequestException();
                if (body?.Status == "0") throw new Fault(ErrorCodes.RegionAmapRejected);
                if (body?.Status != "1" || body.Districts?.FirstOrDefault(x => x.Adcode == code) is not { } match)
                    throw new Fault(ErrorCodes.RegionAmapFailed);
                return match;
            }
            catch (Exception ex) when (attempt < 3 && !token.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or IOException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 << attempt), token);
            }
        }
    }
}
