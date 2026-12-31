using Lazy.Captcha.Core;
using Lazy.Captcha.Core.Generator;
using Lazy.Captcha.Core.Generator.Code;
using Lazy.Captcha.Core.Generator.Image;
using Lazy.Captcha.Core.Generator.Image.Option;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Altcha;
using Microsoft.AspNetCore.DataProtection;

namespace LuXiu.Core;

/// <summary>验证码挑战。图形模式使用图片，ALTCHA 模式使用签名挑战对象。</summary>
/// <param name="Mode">ARITHMETIC、ANIMATED 或 ALTCHA。</param>
/// <param name="CaptchaId">当前企业内的一次性挑战标识。</param>
/// <param name="ImageBase64">仅图形模式返回图片 Data URL。</param>
/// <param name="ExpiresIn">有效秒数。</param>
/// <param name="Challenge">ALTCHA v2 挑战。交给本地组件原样求解，禁止转换参数值类型。</param>
public record CaptchaImage([Required] string Mode, [Required] string CaptchaId, string? ImageBase64,
    [Required] int ExpiresIn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Challenge? Challenge = null);

/// <summary>提交一次性标识和 ALTCHA 组件输出的完整 Base64 载荷。</summary>
/// <param name="CaptchaId">签发时返回的标识。</param>
/// <param name="Payload">ALTCHA v2 组件生成的 Base64 字符串，包含原始 challenge 和 solution。</param>
public record CaptchaVerification([Required] string CaptchaId,
    [Required, MaxLength(CaptchaVerification.MaxPayloadLength)] string Payload)
{
    internal const int MaxPayloadLength = 16 * 1024;
}

/// <summary>登录时一并提交验证码标识和一次性通行码。</summary>
/// <param name="CaptchaId">已通过验证的挑战标识。</param>
/// <param name="CaptchaCode">提交至登录接口的通行码，仅可使用一次。</param>
/// <param name="ExpiresIn">有效秒数，至多 60 秒。</param>
public record CaptchaPass([Required] string CaptchaId, [Required] string CaptchaCode, [Required] int ExpiresIn);

/// <summary>图形验证码渲染器。</summary>
public interface ICaptchaRenderer
{
    /// <summary>将题面绘制为图像数据地址。</summary>
    string Render(string text, bool animated);
}

/// <summary>使用内置字体离线生成动态或算术验证码。</summary>
public sealed class CaptchaRenderer : ICaptchaRenderer
{
    /// <inheritdoc/>
    public string Render(string text, bool animated)
    {
        var options = new CaptchaImageGeneratorOption
        {
            Animation = animated, Width = 160, Height = 50, FontSize = 32,
            FontFamily = DefaultFontFamilies.Kaiti,
            BackgroundColor = SkiaSharp.SKColors.White,
            ForegroundColors = [SkiaSharp.SKColors.DarkBlue, SkiaSharp.SKColors.DarkGreen, SkiaSharp.SKColors.DarkRed]
        };
        var image = new DefaultCaptchaImageGenerator().Generate(text, options);
        return (animated ? "data:image/gif;base64," : "data:image/png;base64,") + Convert.ToBase64String(image);
    }
}

/// <summary>按租户签发挑战，离线验证并一次性消费登录凭证。</summary>
public sealed class Captchas(RuntimeSettingService settings, ISessions sessions, ICaptchaRenderer renderer,
    IDataProtectionProvider protection, TimeProvider clock)
{
    /// <summary>是否启用。</summary>
    public bool Enabled => settings.Number("captcha.enabled") == 1;
    /// <summary>当前租户选用的挑战模式。</summary>
    public string Mode => settings.Text("captcha.mode");
    private string Key(string id) => $"{settings.TenantId}:captcha:{id}";
    private string ChallengeKey(string id) => $"{settings.TenantId}:captcha:altcha:{id}";
    private string Digest(string id, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Mode + ":" + id + ":" + code.ToUpperInvariant())));

    /// <summary>签发限时挑战。每个 ALTCHA 挑战使用各自的签名密钥，只在服务端保留受保护的验证材料。</summary>
    public CaptchaImage Issue()
    {
        var mode = Mode;
        if (mode == "TURNSTILE") throw new Fault(ErrorCodes.CaptchaInvalid);
        var seconds = settings.Number("captcha.ttl_seconds");
        var id = Guid.NewGuid().ToString("N");
        if (mode == "ALTCHA")
        {
            var key = ChallengeKey(id);
            var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(64));
            var challenge = AltchaPow.CreateChallenge(new CreateChallengeOptions
            {
                Algorithm = "PBKDF2/SHA-256", Cost = 5000, Counter = RandomNumberGenerator.GetInt32(100, 401),
                ExpiresAt = clock.GetUtcNow().AddSeconds(seconds),
                HmacSignatureSecret = secret[..64], HmacKeySignatureSecret = secret[64..]
            });
            sessions.SaveChallenge(key, protection.CreateProtector(key).Protect(secret), TimeSpan.FromSeconds(seconds));
            return new(mode, id, null, seconds, challenge);
        }
        var (text, answer) = mode switch
        {
            "ANIMATED" => new DefaultCaptchaCodeGenerator(CaptchaType.WORD_NUMBER_UPPER).Generate(4),
            "ARITHMETIC" => new DefaultCaptchaCodeGenerator(CaptchaType.ARITHMETIC).Generate(1),
            _ => throw new Fault(ErrorCodes.CaptchaInvalid)
        };
        var image = renderer.Render(text, animated: true);
        sessions.SaveChallenge(Key(id), Digest(id, answer), TimeSpan.FromSeconds(seconds));
        return new(mode, id, image, seconds);
    }

    /// <summary>原子消费挑战后离线校验 ALTCHA 签名和解答，成功后签发一次性登录通行码。</summary>
    public CaptchaPass Verify(CaptchaVerification input)
    {
        if (!Enabled || Mode != "ALTCHA" || !Guid.TryParseExact(input.CaptchaId, "N", out _))
            throw new Fault(ErrorCodes.CaptchaInvalid);
        var key = ChallengeKey(input.CaptchaId);
        var saved = sessions.TakeChallenge(key) ?? throw new Fault(ErrorCodes.CaptchaExpired);
        if (input.Payload is not { Length: > 0 and <= CaptchaVerification.MaxPayloadLength }) throw new Fault(ErrorCodes.CaptchaInvalid);
        try
        {
            var secret = protection.CreateProtector(key).Unprotect(saved);
            var payload = JsonSerializer.Deserialize<Payload>(Convert.FromBase64String(input.Payload), AltchaJson.SerializerOptions);
            if (payload is not { Challenge.Parameters: not null, Solution.DerivedKey.Length: > 0 } ||
                string.IsNullOrWhiteSpace(payload.Challenge.Signature))
                throw new Fault(ErrorCodes.CaptchaInvalid);
            var result = AltchaPow.VerifySolution(new VerifySolutionOptions
            {
                Challenge = payload.Challenge, Solution = payload.Solution,
                HmacSignatureSecret = secret[..64], HmacKeySignatureSecret = secret[64..]
            });
            if (result.Expired) throw new Fault(ErrorCodes.CaptchaExpired);
            if (!result.Verified) throw new Fault(ErrorCodes.CaptchaInvalid);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or JsonException or CryptographicException)
        {
            throw new Fault(ErrorCodes.CaptchaInvalid);
        }
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var seconds = Math.Min(60, settings.Number("captcha.ttl_seconds"));
        sessions.SaveChallenge(Key(input.CaptchaId), Digest(input.CaptchaId, code), TimeSpan.FromSeconds(seconds));
        return new(input.CaptchaId, code, seconds);
    }

    /// <summary>按开关校验并消费验证码。</summary>
    public void Validate(string? id, string? code)
    {
        if (!Enabled) return;
        if (string.IsNullOrWhiteSpace(id)) throw new Fault(ErrorCodes.CaptchaRequired);
        if (!Guid.TryParseExact(id, "N", out _)) throw new Fault(ErrorCodes.CaptchaInvalid);
        var expected = sessions.TakeChallenge(Key(id));
        if (string.IsNullOrWhiteSpace(code)) throw new Fault(ErrorCodes.CaptchaRequired);
        if (expected == null) throw new Fault(ErrorCodes.CaptchaExpired);
        if (code.Length > 64 || !CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expected), Convert.FromHexString(Digest(id, code))))
            throw new Fault(ErrorCodes.CaptchaInvalid);
    }
    internal bool External => Enabled && Mode == "TURNSTILE";

    internal async Task Check(LoginRequest input, IHttpClientFactory clients, CancellationToken ct)
    {
        if (!External) { Validate(input.CaptchaId, input.CaptchaCode); return; }
        var response = input.ChallengeResponse ?? input.CaptchaCode;
        if (string.IsNullOrWhiteSpace(response)) throw new Fault(ErrorCodes.CaptchaRequired);
        if (response.Length > 2048) throw new Fault(ErrorCodes.CaptchaInvalid);
        try
        {
            using var client = clients.CreateClient("challenge");
            using var body = new FormUrlEncodedContent(new Dictionary<string, string>
                { ["secret"] = settings.Secret("captcha.secret"), ["response"] = response });
            using var reply = await client.PostAsync(settings.Text("captcha.verify_url"), body, ct);
            reply.EnsureSuccessStatusCode();
            using var json = System.Text.Json.JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            if (!json.RootElement.GetProperty("success").GetBoolean()) throw new Fault(ErrorCodes.CaptchaInvalid);
        }
        catch (Fault) { throw; }
        catch (Exception) when (!ct.IsCancellationRequested) { throw new Fault(ErrorCodes.ExternalChallengeUnavailable); }
    }
}
