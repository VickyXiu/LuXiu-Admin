using Altcha;
using System.Text.Json;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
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
    public async Task ArithmeticIsDefaultAndOfflineAltchaIsBoundToTheChallengeTenantAndSingleUse()
    {
        var renderer = new RecordingRenderer();
        using var isolated = new Host
        {
            UseDefaultCaptcha = true,
            TestServices = s => s.AddSingleton<ICaptchaRenderer>(renderer)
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
        await probe.EditSetting("captcha.mode", "SLIDE", 400);
        var selected = await probe.EditSetting("captcha.mode", "ALTCHA");
        Assert.Equal("ARITHMETIC", selected["builtInValue"]!.ToString());
        Assert.Equal(new[] { "ALTCHA", "ANIMATED", "ARITHMETIC", "TURNSTILE" },
            selected["allowedValues"]!.AsArray().Select(value => value!.ToString()));
        Assert.Equal("ALTCHA", (await probe.Call("auth/tenant-branding"))["captchaMode"]!.ToString());
        async Task<(string Id, Payload Payload)> ChallengeForLogin(string query = "")
        {
            var reply = await probe.Call("auth/captcha" + query);
            Assert.Equal("ALTCHA", reply["mode"]!.ToString());
            Assert.Null(reply["imageBase64"]);
            Assert.Null(reply["sliderImageBase64"]);
            var parameters = reply["challenge"]!["parameters"]!;
            Assert.Null(parameters["counter"]);
            foreach (var name in new[] { "algorithm", "nonce", "salt", "cost", "keyLength", "keyPrefix", "keySignature", "expiresAt" })
                Assert.False(string.IsNullOrWhiteSpace(parameters[name]?.ToString()), name);
            Assert.False(string.IsNullOrWhiteSpace(reply["challenge"]!["signature"]?.ToString()));
            var challenge = reply["challenge"]!.Deserialize<Challenge>(AltchaJson.SerializerOptions)!;
            Assert.Equal("PBKDF2/SHA-256", challenge.Parameters.Algorithm);
            Assert.True(challenge.Parameters.ExpiresAt > DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var solution = AltchaPow.SolveChallenge(new SolveChallengeOptions { Challenge = challenge }, limit.Token);
            return (reply["captchaId"]!.ToString(), new() { Challenge = challenge, Solution = solution });
        }
        static object Attempt(string captchaId, Payload solution) => new
        {
            captchaId, payload = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(solution, AltchaJson.SerializerOptions))
        };
        var first = await ChallengeForLogin();
        var second = await ChallengeForLogin();
        Assert.Equal(ErrorCodes.CaptchaInvalid, (await probe.Call(verify, Attempt(first.Id, second.Payload), 400))["code"]!.ToString());
        Assert.Equal(ErrorCodes.CaptchaExpired, (await probe.Call(verify, Attempt(first.Id, first.Payload), 400))["code"]!.ToString());
        var pass = await probe.Call(verify, Attempt(second.Id, second.Payload));
        Assert.Equal(second.Id, pass["captchaId"]!.ToString());
        Assert.Equal(60, Number(pass, "expiresIn"));
        await probe.Call(verify, Attempt(second.Id, second.Payload), 400);
        var login = LoginInput(second.Id, pass["captchaCode"]!.ToString());
        probe.Token(await probe.Call("auth/login", login));
        await probe.Call("auth/login", login, 400);
        var malformed = await probe.Call("auth/captcha");
        var invalid = await probe.Call(verify, new { captchaId = malformed["captchaId"]!.ToString(), payload = "!" }, 400);
        Assert.Equal(ErrorCodes.CaptchaInvalid, invalid["code"]!.ToString());
        var tenant = await probe.CreateTenant(1, isolated.Password);
        var third = await ChallengeForLogin();
        await probe.Call(verify + "?tenantCode=" + tenant["code"], Attempt(third.Id, third.Payload), 400);
        var systemPass = await probe.Call(verify, Attempt(third.Id, third.Payload));
        var tenantLogin = new { tenantId = Id(tenant), account = "owner", password = isolated.Password,
            captchaId = third.Id, captchaCode = systemPass["captchaCode"]!.ToString() };
        var rejected = await probe.Call("auth/login", tenantLogin, 400);
        Assert.Equal(ErrorCodes.CaptchaExpired, rejected["code"]!.ToString());
        var tenantBrand = await probe.Call("auth/tenant-branding?tenantCode=" + tenant["code"]);
        Assert.Equal("ALTCHA", tenantBrand["captchaMode"]!.ToString());
        var query = "?tenantCode=" + tenant["code"];
        var fourth = await ChallengeForLogin(query);
        var tenantPass = await probe.Call(verify + query, Attempt(fourth.Id, fourth.Payload));
        var owner = await probe.Call("auth/login", new
        {
            tenantId = Id(tenant), account = "owner", password = isolated.Password,
            captchaId = fourth.Id, captchaCode = tenantPass["captchaCode"]!.ToString()
        });
        Assert.Equal(Id(tenant), owner["user"]!["tenantId"]!.ToString());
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
