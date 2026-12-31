using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using LuXiu.Application;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    private async Task<JsonNode> EditSetting(string code, string value, int status = 200)
    {
        var result = await Call("parameters?keyword=" + code);
        var row = result["items"]!.AsArray().Single(p => p!["code"]!.ToString() == code)!;
        row["defaultValue"] = value;
        return await Call("parameters/" + Id(row), row, status, "PUT");
    }

    [Fact]
    public async Task HotParametersAffectAnonymousRequestsAndNextTenantRequest()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        var branding = "auth/tenant-branding";
        Assert.False((await client.Call(branding)).AsObject().ContainsKey("allowTenantSelect"));
        await client.EditSetting("branding.allow_tenant_select", "0");
        Assert.False((await client.Call(branding)).AsObject().ContainsKey("allowTenantSelect"));
        await client.EditSetting("captcha.enabled", "1");
        Assert.True((await client.Call(branding))["captchaEnabled"]!.GetValue<bool>());
        var rejected = await client.Call("auth/login", new { account = isolated.SuperAccount, password = isolated.Password }, 400);
        Assert.Equal(ErrorCodes.CaptchaRequired, rejected["code"]!.ToString());
        await client.EditSetting("captcha.mode", "TURNSTILE", 400);
        await client.EditSetting("captcha.enabled", "0");
        await client.Login();
        await client.EditSetting("pagination.max_size", "7");
        Assert.Equal(7, Number(await client.Call("auth/me"), "defaultPageSize"));
        await client.Call("parameters?pageSize=8", status: 400);
        await client.EditSetting("excel.import.max_rows", "1");
        await client.EditSetting("excel.import.max_upload_bytes", "2048");
        await client.EditSetting("file.preview_media_types", "text/html", 400);
        await client.EditSetting("file.preview_media_types", "text/plain");
        await client.EditSetting("print.max_width", "2500");
        await client.EditSetting("report.max_export_rows", "6000");
        var tenant = Id(await client.CreateTenant());
        await client.Switch(tenant);
        Assert.Equal(7, Number(await client.Call("auth/me"), "maxPageSize"));
        var limits = await client.Call("org-imports/limits");
        Assert.Equal(1, Number(limits, "maxRows"));
        Assert.Equal(2048, Number(limits, "maxUploadBytes"));
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent("orgs"), "kind");
        body.Add(new StringContent("UPSERT"), "mode");
        body.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("code,name,parentCode,orgType,sortNo,remark,status\na,One,,301,1,,1\nb,Two,,301,2,,1\n")), "file", "orgs.csv");
        using var preview = await http.PostAsync("org-imports/preview", body);
        Assert.Equal(ErrorCodes.ImportRowsInvalid, (await preview.Content.ReadFromJsonAsync<JsonObject>())!["code"]!.ToString());
        Assert.Equal("text/plain", Assert.Single((await client.Call("files/limits"))["previewTypes"]!.AsArray())!.ToString());
        Assert.Equal(2500, Number(await client.Call("print-templates/limits"), "maxWidth"));
        Assert.Equal(6000, Number(await client.Call("reports/limits"), "maxExportRows"));
        await client.OverridePolicy("print.max_width", "2600");
        Assert.Equal(2600, Number(await client.Call("print-templates/limits"), "maxWidth"));
        Assert.True((await client.Call("auth/me"))["isSuperAdmin"]!.GetValue<bool>());
        await client.Call("tenants");
    }

    [Fact]
    public async Task SensitiveRuntimeSettingsProtectKeepMaskAndRestore()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        foreach (var code in new[] { "mail.password", "captcha.secret", "region.amap_key" })
        {
            var raw = Guid.NewGuid().ToString("N");
            var saved = await client.EditSetting(code, raw);
            Assert.Equal("******", saved["defaultValue"]!.ToString());
            var path = "parameters/" + Id(saved);
            string Stored()
            {
                using var scope = isolated.Services.CreateScope();
                var services = scope.ServiceProvider;
                var row = services.GetRequiredService<Database>().Main.Get<Parameter>(long.Parse(Id(saved)));
                Assert.True(row.IsSecret && row.IsTenantOverridable == (code == "region.amap_key") && row.BuiltIn);
                Assert.True(row.DefaultValue.Length > 0 && !row.DefaultValue.Contains(raw));
                Assert.True(services.GetRequiredService<SecretValueService>().Reveal($"{Store.System}:parameter:{code}", row.DefaultValue) == raw);
                return row.DefaultValue;
            }
            var cipher = Stored();
            var kept = await client.EditSetting(code, "");
            Assert.True(Stored() == cipher);
            using var export = await http.PostAsJsonAsync("exports/parameters", new { format = "csv", keyword = code });
            export.EnsureSuccessStatusCode();
            foreach (var text in new[] { await export.Content.ReadAsStringAsync(), await http.GetStringAsync(path),
                await http.GetStringAsync("parameters?keyword=" + code) })
                Assert.True(text.Contains("******") && !text.Contains(raw) && !text.Contains(cipher));
        Assert.True(kept["hasSecretValue"]!.GetValue<bool>());
        }
    }

    [Fact]
    public async Task MailAndArchiveReadCommittedChangesWithoutRestart()
    {
        using var isolated = new Host();
        var client = new ApiTests(isolated);
        using var http = client.api;
        await client.Login();
        using var scope = isolated.Services.CreateScope();
        var sender = ActivatorUtilities.CreateInstance<SmtpEmailChannelService>(scope.ServiceProvider);
        Task<bool> Deliver() => sender.SendAsync(new(), new User { Email = "user@example.org" }, "Info", "/action", default);
        await client.EditSetting("mail.mode", "SMTP");
        Assert.False(await Deliver());
        await client.EditSetting("mail.mode", "CAPTURE");
        await client.EditSetting("web.public_origin", "https://app.example.org");
        Assert.True(await Deliver());
        var file = Assert.Single(Directory.GetFiles(Path.Combine(isolated.Root, "mail"), "*.eml"));
        using var message = MimeKit.MimeMessage.Load(file);
        Assert.Contains("https://app.example.org/action", message.TextBody);
        await client.EditSetting("mail.delivery_interval_ms", "35000");
        var db = scope.ServiceProvider.GetRequiredService<Database>().Main;
        var task = db.Rows<ScheduledTask>().First(t => t.Code == ScheduledTaskSeed.Mail);
        Assert.Equal("35000ms", task.CronExpression);
        await client.EditSetting("log_archive.zone", "UTC");
        await client.EditSetting("log_archive.batch_size", "183");
        var limits = await client.Call("audit/archive-settings/limits");
        Assert.Equal("UTC", limits["timeZone"]!.ToString());
        Assert.Equal(183, Number(limits, "batchSize"));
        await client.EditSetting("notification.allowed_webhook_origins", "https://example.org/path", 400);
    }
}
