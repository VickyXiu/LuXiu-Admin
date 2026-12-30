using Lazy.SlideCaptcha.Core.Generator;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private sealed class RecordingSlide(DefaultCaptchaImageGenerator generator, Action<int> capture) : ICaptchaImageGenerator
    {
        public CaptchaImageData Generate()
        {
            var data = generator.Generate();
            capture(data.X);
            return data;
        }
    }

    private static int SingleDigitResult(string text)
    {
        Assert.Matches(@"\A[0-9][+-][0-9]\z", text);
        int left = text[0] - '0', right = text[2] - '0';
        return text[1] == '+' ? left + right : left - right;
    }

    [Fact]
    public void ArithmeticGeneratorProducesSingleDigitOperandsAndAtMostTwoDigitAnswers()
    {
        var generator = new Lazy.Captcha.Core.Generator.Code.DefaultCaptchaCodeGenerator(
            Lazy.Captcha.Core.Generator.CaptchaType.ARITHMETIC);
        for (var i = 0; i < 256; i++)
        {
            var (text, answer) = generator.Generate(1);
            var actual = int.Parse(answer);
            Assert.InRange(actual, -99, 99);
            Assert.Equal(SingleDigitResult(text), actual);
        }
    }

    [Fact]
    public async Task ArithmeticCaptchaIsDefaultAndExplicitSlideChecksTrackAndSingleUse()
    {
        int target = 0;
        var renderer = new RecordingRenderer();
        using var isolated = new Host
        {
            UseDefaultCaptcha = true,
            TestServices = s =>
            {
                s.AddScoped<ICaptchaImageGenerator>(sp => new RecordingSlide(
                    ActivatorUtilities.CreateInstance<DefaultCaptchaImageGenerator>(sp), x => target = x));
                s.AddSingleton<ICaptchaRenderer>(renderer);
            }
        };
        var probe = new ApiTests(isolated);
        const string verify = "auth/captcha/verify";
        var brand = await probe.Call("auth/tenant-branding");
        Assert.Equal("ARITHMETIC", ParameterSeed.InitialCaptchaMode);
        Assert.Equal("ARITHMETIC", brand["captchaMode"]!.ToString());
        Assert.True(brand["captchaEnabled"]!.GetValue<bool>());
        object LoginInput(string captchaId, string captchaCode) =>
            new { account = isolated.SuperAccount, password = isolated.Password, captchaId, captchaCode };
        var arithmetic = await probe.Call("auth/captcha");
        Assert.Equal("ARITHMETIC", arithmetic["mode"]!.ToString());
        var image = arithmetic["imageBase64"]!.GetValue<string>();
        Assert.StartsWith("data:image/gif;base64,", image);
        using (var codec = SkiaSharp.SKCodec.Create(new MemoryStream(Convert.FromBase64String(image.Split(',')[1]))))
        {
            Assert.Equal(SkiaSharp.SKEncodedImageFormat.Gif, codec.EncodedFormat);
            Assert.True(codec.FrameCount > 1);
        }
        Assert.Null(arithmetic["sliderImageBase64"]);
        var result = SingleDigitResult(renderer.LastCode);
        var input = LoginInput(arithmetic["captchaId"]!.ToString(), result.ToString());
        probe.Token(await probe.Call("auth/login", input));
        await probe.Call("auth/login", input, 400);

        await probe.EditSetting("captcha.mode", "LOCAL", 400);
        var selected = await probe.EditSetting("captcha.mode", "SLIDE");
        Assert.Equal("ARITHMETIC", selected["builtInValue"]!.ToString());
        Assert.Equal(new[] { "SLIDE", "ANIMATED", "ARITHMETIC", "TURNSTILE" },
            selected["allowedValues"]!.AsArray().Select(value => value!.ToString()));
        Assert.Equal("SLIDE", (await probe.Call("auth/tenant-branding"))["captchaMode"]!.ToString());

        static void AssertColorImage(SkiaSharp.SKBitmap bitmap)
        {
            Assert.NotNull(bitmap);
            // 忽略透明区域和近灰色像素，避免把透明拼块或灰度占位图当成有效底图。
            Assert.Contains(bitmap.Pixels, pixel => pixel.Alpha == 255 &&
                (Math.Abs(pixel.Red - pixel.Green) >= 8 || Math.Abs(pixel.Green - pixel.Blue) >= 8 ||
                 Math.Abs(pixel.Blue - pixel.Red) >= 8));
        }
        async Task<string> Challenge()
        {
            var image = await probe.Call("auth/captcha");
            Assert.Equal("SLIDE", image["mode"]!.ToString());
            Assert.Null(image["sliderX"]);
            using var background = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(image["imageBase64"]!.ToString().Split(',')[1]));
            using var piece = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(image["sliderImageBase64"]!.ToString().Split(',')[1]));
            AssertColorImage(background);
            AssertColorImage(piece);
            Assert.Equal((background.Width, background.Height), (Number(image, "backgroundWidth"), Number(image, "backgroundHeight")));
            Assert.Equal((piece.Width, piece.Height), (Number(image, "sliderWidth"), Number(image, "sliderHeight")));
            Assert.InRange(Number(image, "sliderY"), 0, background.Height - piece.Height);
            Assert.InRange(target, 1, background.Width - piece.Width);
            await Task.Delay(350);
            return image["captchaId"]!.ToString();
        }
        object Attempt(string captchaId, int end, bool flat = false) => new
        {
            captchaId, tracks = Enumerable.Range(0, 16).Select(i => new { x = end * i / 15, y = flat ? 0 : i % 3, t = i * 22 })
        };
        var first = await Challenge();
        await probe.Call(verify, Attempt(first, target - 10), 400);
        await probe.Call(verify, Attempt(first, target), 400);
        var second = await Challenge();
        await probe.Call(verify, Attempt(second, target, true), 400);
        var third = await Challenge();
        var pass = await probe.Call(verify, Attempt(third, target));
        Assert.Equal(third, pass["captchaId"]!.ToString());
        Assert.Equal(60, Number(pass, "expiresIn"));
        await probe.Call(verify, Attempt(third, target), 400);
        var login = LoginInput(third, pass["captchaCode"]!.ToString());
        probe.Token(await probe.Call("auth/login", login));
        await probe.Call("auth/login", login, 400);
        var tenant = await probe.CreateTenant(1, isolated.Password);
        var fourth = await Challenge();
        await probe.Call(verify + "?tenantCode=" + tenant["code"], Attempt(fourth, target), 400);
        var systemPass = await probe.Call(verify, Attempt(fourth, target));
        var tenantLogin = new { tenantId = Id(tenant), account = "owner", password = isolated.Password,
            captchaId = fourth, captchaCode = systemPass["captchaCode"]!.ToString() };
        var rejected = await probe.Call("auth/login", tenantLogin, 400);
        Assert.Equal(ErrorCodes.CaptchaExpired, rejected["code"]!.ToString());
        var tenantBrand = await probe.Call("auth/tenant-branding?tenantCode=" + tenant["code"]);
        Assert.Equal("SLIDE", tenantBrand["captchaMode"]!.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NewTenantCaptchaInheritsGlobalTurnstileConfiguration(int kind)
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        await probe.Login();
        await probe.EditSetting("captcha.mode", "TURNSTILE");
        var tenant = await probe.CreateTenant(kind);
        var brand = await probe.Call("auth/tenant-branding?tenantCode=" + tenant["code"]);
        Assert.Equal("TURNSTILE", brand["captchaMode"]!.ToString());
        Assert.Equal((await probe.Call("auth/tenant-branding"))["siteKey"]?.ToString(), brand["siteKey"]?.ToString());
        Assert.Equal("TURNSTILE", (await probe.Call("auth/tenant-branding"))["captchaMode"]!.ToString());
    }

    [Fact]
    public async Task WatermarkPolicyIsTenantScopedAndChangesImmediately()
    {
        using var isolated = new Host();
        var probe = new ApiTests(isolated);
        await probe.Login();
        async Task<WatermarkConfig> Current()
        {
            var config = (await probe.Call("auth/me"))["watermarkConfig"]!;
            return new(config["enabled"]!.GetValue<bool>(), Number(config, "gapX"), Number(config, "gapY"),
                Number(config, "opacity"), Number(config, "fontSize"));
        }
        var original = new WatermarkConfig(true, 200, 160, 7, 14);
        Assert.Equal(original, await Current());
        var systemToken = probe.api.DefaultRequestHeaders.Authorization;
        var tenant = await probe.NewOwner(2);
        foreach (var (code, invalid, valid) in new[] { ("enabled", "2", "0"), ("gap_x", "79", "80"),
            ("gap_y", "601", "600"), ("opacity", "31", "2"), ("font_size", "9", "28") })
        {
            await probe.OverridePolicy("watermark." + code, invalid, 400);
            await probe.OverridePolicy("watermark." + code, valid);
        }
        Assert.Equal(new WatermarkConfig(false, 80, 600, 2, 28), await Current());
        var tenantConfig = (await probe.Call("auth/me"))["watermarkConfig"];
        probe.api.DefaultRequestHeaders.Authorization = systemToken;
        Assert.Equal(original, await Current());
        var switched = await probe.Call("auth/change-tenant", new { tenantId = Id(tenant) });
        Assert.True(JsonNode.DeepEquals(tenantConfig, switched["user"]!["watermarkConfig"]));
    }
}
