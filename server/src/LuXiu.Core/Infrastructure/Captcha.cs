using Lazy.Captcha.Core;
using Lazy.Captcha.Core.Generator;
using Lazy.Captcha.Core.Generator.Code;
using Lazy.Captcha.Core.Generator.Image;
using Lazy.Captcha.Core.Generator.Image.Option;
using Lazy.SlideCaptcha.Core;
using Lazy.SlideCaptcha.Core.Validator;
using System.Security.Cryptography;
using System.Text;
using SlideGenerator = Lazy.SlideCaptcha.Core.Generator.ICaptchaImageGenerator;

namespace LuXiu.Core;

/// <summary>验证码挑战。图片为 Data URL，滑块坐标和尺寸均按原图像素。</summary>
public record CaptchaImage(string Mode, string CaptchaId, string ImageBase64, int ExpiresIn,
    string? SliderImageBase64 = null, int? BackgroundWidth = null, int? BackgroundHeight = null,
    int? SliderWidth = null, int? SliderHeight = null, int? SliderY = null);

/// <summary>以按下位置为原点的整数位移，T 为按下后的毫秒数。</summary>
public record CaptchaPoint(int X, int Y, int T);

/// <summary>按时间顺序提交原图像素位移，至少十点。</summary>
public record CaptchaVerification(string CaptchaId, CaptchaPoint[] Tracks);

/// <summary>登录时一并提交验证码标识和一次性通行码。</summary>
public record CaptchaPass(string CaptchaId, string CaptchaCode, int ExpiresIn);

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

/// <summary>租户隔离的验证码签发、轨迹校验和原子消费。</summary>
public sealed class Captchas(PlatformSettings settings, ISessions sessions, ICaptchaRenderer renderer,
    SlideGenerator slides, IValidator validator, TimeProvider clock)
{
    /// <summary>是否启用。</summary>
    public bool Enabled => settings.Number("captcha.enabled") == 1;
    /// <summary>当前租户选用的挑战模式。</summary>
    public string Mode => settings.Text("captcha.mode");
    private string Key(string id) => $"{settings.TenantId}:captcha:{id}";
    private string PuzzleKey(string id) => $"{settings.TenantId}:captcha:slide:{id}";
    private string Digest(string id, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Mode + ":" + id + ":" + code.ToUpperInvariant())));

    private sealed record Puzzle(int X, int Width, int Height, int PieceWidth, int PieceHeight, DateTimeOffset IssuedAt, int Lifetime);

    /// <summary>签发限时验证码，拼图位置只存放在服务端。</summary>
    public CaptchaImage Issue()
    {
        var mode = Mode;
        if (mode == "TURNSTILE") throw new Fault(ErrorCodes.CaptchaInvalid);
        var seconds = settings.Number("captcha.ttl_seconds");
        var id = Guid.NewGuid().ToString("N");
        if (mode == "SLIDE")
        {
            var data = slides.Generate();
            data.Check();
            // 库返回等高透明条。裁出拼块后前端直接按 sliderY 放置。
            using var strip = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(data.SliderImageBase64.Split(',')[1]));
            using var piece = new SkiaSharp.SKBitmap();
            if (!strip.ExtractSubset(piece, SkiaSharp.SKRectI.Create(0, data.Y, data.SliderImageWidth, data.SliderImageHeight)))
                throw new InvalidOperationException("Invalid slider image dimensions.");
            using var png = piece.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            var puzzle = new Puzzle(data.X, data.BackgroundImageWidth, data.BackgroundImageHeight, piece.Width, piece.Height,
                clock.GetUtcNow(), seconds);
            sessions.SaveChallenge(PuzzleKey(id), JsonSerializer.Serialize(puzzle), TimeSpan.FromSeconds(seconds));
            return new(mode, id, data.BackgroundImageBase64, seconds, "data:image/png;base64," + Convert.ToBase64String(png.ToArray()),
                puzzle.Width, puzzle.Height, piece.Width, piece.Height, data.Y);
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

    /// <summary>每个拼图只有一次验证机会。通行码按租户限时存储且只能用于登录一次。</summary>
    public CaptchaPass Verify(CaptchaVerification input)
    {
        if (!Enabled || Mode != "SLIDE" || !Guid.TryParseExact(input.CaptchaId, "N", out _))
            throw new Fault(ErrorCodes.CaptchaInvalid);
        var raw = sessions.TakeChallenge(PuzzleKey(input.CaptchaId)) ?? throw new Fault(ErrorCodes.CaptchaExpired);
        var puzzle = JsonSerializer.Deserialize<Puzzle>(raw)!;
        var now = clock.GetUtcNow();
        var age = now - puzzle.IssuedAt;
        if (age.TotalSeconds >= puzzle.Lifetime) throw new Fault(ErrorCodes.CaptchaExpired);
        var points = input.Tracks;
        if (points is not { Length: >= 10 and <= 1200 } || points.Any(p => p == null ||
            p.X < -puzzle.Width || p.X > puzzle.Width || p.Y < -puzzle.Height || p.Y > puzzle.Height || p.T < 0))
            throw new Fault(ErrorCodes.CaptchaInvalid);
        var elapsed = points[^1].T;
        if (elapsed - points[0].T < 300 || elapsed > age.TotalMilliseconds + 250 ||
            points[^1].X > puzzle.Width - puzzle.PieceWidth)
            throw new Fault(ErrorCodes.CaptchaInvalid);
        for (var i = 1; i < points.Length; i++)
            if (points[i].T < points[i - 1].T) throw new Fault(ErrorCodes.CaptchaInvalid);
        var track = new SlideTrack
        {
            BackgroundImageWidth = puzzle.Width, BackgroundImageHeight = puzzle.Height,
            SliderImageWidth = puzzle.PieceWidth, SliderImageHeight = puzzle.PieceHeight,
            StartTime = now.UtcDateTime.AddMilliseconds(-elapsed), EndTime = now.UtcDateTime,
            Tracks = points.Select(p => new Track { X = p.X, Y = p.Y, T = p.T }).ToList()
        };
        if (!validator.Validate(track, new CaptchaValidateData((float)puzzle.X / puzzle.Width, 3f / puzzle.Width)))
            throw new Fault(ErrorCodes.CaptchaInvalid);
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        int seconds = Math.Min(60, puzzle.Lifetime);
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
