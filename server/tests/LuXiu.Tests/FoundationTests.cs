using System.Text.Json.Nodes;
using System.Text;
using LuXiu.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Fact]
    public async Task LanguageManagementAndActiveSelection()
    {
        Assert.Equal(2, (await Call("languages/active")).AsArray().Count);
        await Call("languages", status: 401);
        await Login();
        var rows = (await Call("languages"))["items"]!.AsArray();
        var zh = rows.Single(l => l!["code"]!.ToString() == "zh-CN")!;
        var en = rows.Single(l => l!["code"]!.ToString() == "en-US")!;
        await Call("languages/" + Id(en), status: 409, method: "DELETE");
        await Call("languages/" + Id(en), new { weekStart = 1, direction = "LTR", isDefault = false, code = "en-US", name = "English", active = false }, method: "PUT");
        await Call("languages/" + Id(zh), new { weekStart = 1, direction = "LTR", isDefault = false, code = "zh-CN", name = "中文", active = false }, 409, "PUT");
        await Call("languages/" + Id(en), new { active = true, weekStart = 1, direction = "LTR", isDefault = false, code = "en-US", name = "English" }, method: "PUT");
        var fr = Id(await Call("languages", new { active = true, weekStart = 1, direction = "LTR", isDefault = false, name = "Français", code = "fr-FR" }, 201));
        Language("fr-FR");
        var text = await Call("lang-texts", new { entityName = "SysErrorCode", entityId = "0",
            fieldName = "EXPIRY_BUCKET_INVALID", langCode = "fr-FR", content = "Période inconnue." }, 201);
        using var response = await api.GetAsync("tenants?expiryBucket=unknown");
        Assert.Equal("fr-FR", Assert.Single(response.Content.Headers.ContentLanguage));
        Assert.Equal("Période inconnue.", JsonNode.Parse(await response.Content.ReadAsStringAsync())!["message"]!.ToString());
        await Call("languages/" + fr, status: 409, method: "DELETE");
        await Call("lang-texts/" + Id(text), method: "DELETE");
        await Call("languages/" + fr, method: "DELETE");
        Assert.Equal(2, (await Call("languages/active")).AsArray().Count);
    }

    [Fact]
    public async Task TranslationBatchIsImmediateAndDoesNotMutateSources()
    {
        await Login();
        Language("en-US");
        async Task<JsonNode> Home() => Flatten(await Call("menus/my")).Single(m => m["code"]!.ToString() == "home");
        async Task Batch(string entityName, string entityId, string fieldName, string content) =>
            await Call("lang-texts/batch", new { entityName, entityId, fieldName,
                translations = new[] { new { langCode = "en-US", content } } }, method: "PUT");
        var home = await Home();
        var sourceTitle = (await Call("menus/" + Id(home)))["title"]!.ToString();
        var type = (await Call("dict-types?keyword=org_type"))["items"]![0]!;
        var item = (await Call("dicts/all"))["org_type"]![0]!;
        await Batch("SysMenu", Id(home), "title", "Service desk");
        await Batch("SysDictType", Id(type), "name", "Department type");
        await Batch("SysDictData", Id(item), "label", "Head Office");
        var current = await Home();
        Assert.True(current["hasCustomTranslation"]!.GetValue<bool>());
        Assert.Equal("Service desk", current["title"]!.ToString());
        Assert.Equal(sourceTitle, (await Call("menus/" + Id(home)))["title"]!.ToString());
        Assert.Equal("Department type", (await Call("dict-types?keyword=org_type"))["items"]![0]!["name"]!.ToString());
        Assert.Equal("Head Office", (await Call("dicts/all"))["org_type"]![0]!["label"]!.ToString());
        Assert.Equal("Head Office", (await Call("dict-items?dictTypeId=" + Id(type)))["items"]![0]!["label"]!.ToString());
        Assert.NotEqual("Head Office", (await Call("dict-items/" + Id(item)))["label"]!.ToString());
        Language("zh-CN");
        Assert.NotEqual("Head Office", (await Call("dicts/all"))["org_type"]![0]!["label"]!.ToString());
        Language("en-US");
        await Batch("SysErrorCode", "0", "FIELD_TOO_LONG", "Maximum {max} for {field}.");
        var bad = await Call("languages", new { active = true, weekStart = 1, direction = "LTR", isDefault = false, name = new string('z', 101), code = "es-ES" }, 400);
        Assert.Equal("Maximum 100 for name.", bad["message"]!.ToString());
        await Batch("SysErrorCode", "0", "FIELD_TOO_LONG", " ");
        await Batch("SysMenu", Id(home), "title", "");
        await Batch("SysDictType", Id(type), "name", "");
        await Batch("SysDictData", Id(item), "label", "");
        Assert.False((await Home())["hasCustomTranslation"]!.GetValue<bool>());
        Assert.Equal(item["label"]!.ToString(), (await Call("dicts/all"))["org_type"]![0]!["label"]!.ToString());
        var t = await CreateTenant(2);
        await Switch(Id(t));
        var typeId = Id((await Call("dict-types?keyword=org_type"))["items"]![0]!);
        var local = await Call("dict-items", new { ownerScope = "TENANT", isDefault = false, orderNo = 0, status = 1, dictTypeId = typeId, label = "Branch", value = "B1" }, 201);
        await Call("lang-texts");
        await Batch("SysDictData", Id(local), "label", "Local branch");
        Assert.Contains((await Call("dicts/all"))["org_type"]!.AsArray(), n => n!["label"]!.ToString() == "Local branch");
    }

    [Fact]
    public async Task SecretParametersAndTenantOverrides()
    {
        await Login();
        string code = "mail." + Guid.NewGuid().ToString("N");
        string value = Guid.NewGuid().ToString("N");
        object Body(string? defaultValue) => new { code, name = "Key", groupCode = "mail", valueType = "STRING",
            isSecret = true, isTenantOverridable = true, defaultValue };
        var param = await Call("parameters", Body(value), 201);
        Assert.DoesNotContain(value, param.ToString());
        Assert.Equal("******", param["defaultValue"]!.ToString());
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var id = long.Parse(Id(param));
        string encrypted = db.Main.Get<Parameter>(id).DefaultValue;
        Assert.NotEqual(value, encrypted);
        Assert.NotEmpty(encrypted);
        await Call("parameters/" + id, Body(""), method: "PUT");
        Assert.Equal(encrypted, db.Main.Get<Parameter>(id).DefaultValue);
        var t = await CreateTenant(2);
        await Switch(Id(t));
        var local = db.For(db.Main.Get<Tenant>(long.Parse(Id(t))));
        Assert.Empty(local.Effective<Parameter>(x => x.Code == code));
        await Call("parameters/" + id, status: 404);
        var privateId = long.Parse(Id(await Call("parameters", Body(value), 201)));
        Assert.NotEqual(id, privateId);
        var path = "parameters/" + privateId;
        var stored = local.Get<Parameter>(privateId).DefaultValue;
        Assert.NotEqual(value, stored);
        await Call(path, Body(""), method: "PUT");
        Assert.Equal(stored, local.Get<Parameter>(privateId).DefaultValue);
        Assert.Equal(encrypted, db.Main.Get<Parameter>(id).DefaultValue);
    }

    private async Task<JsonNode> UploadForm(string path, byte[] bytes, string fileName, string name, string field, int status)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(field), name);
        if (path == "org-imports/preview") form.Add(new StringContent("UPSERT"), "mode");
        form.Add(new ByteArrayContent(bytes), "file", fileName);
        using var response = await api.PostAsync(path, form);
        var result = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.True(status == (int)response.StatusCode, $"{path} {response.StatusCode} {result["code"]} {result["message"]}");
        return status >= 400 ? result : result["data"]!;
    }

    [Fact]
    public async Task StorageProvidersMatchDictionaryAndRejectAliases()
    {
        await Login();
        await Switch(Id(await CreateTenant()));
        string[] standard = ["LOCAL", "OSS", "MINIO", "S3", "TENCENT_COS"];
        foreach (var (language, label) in new[] { ("zh-CN", "腾讯云 COS"), ("en-US", "Tencent Cloud COS") })
        {
            Language(language);
            var providers = (await Call("dicts/all?codes=storage_provider"))["storage_provider"]!.AsArray();
            Assert.Equal(standard, providers.Select(p => p!["value"]!.ToString()));
            Assert.Equal(label, providers.Last()!["label"]!.ToString());
        }
        foreach (var provider in standard)
        {
            var config = await Call("storage-configs", new { isDefault = false, status = 1, pathStyle = true, name = provider, code = provider,
                provider, endpoint = "https://storage.example.org", bucket = "files" }, 201);
            var detail = await Call("storage-configs/" + Id(config));
            Assert.Equal(provider, detail["provider"]!.ToString());
        }
        foreach (var provider in new[] { "oss", "OTHER" })
        {
            await Call("storage-configs", new { isDefault = false, status = 1, pathStyle = true, name = "Other", code = "other", provider,
                endpoint = "https://storage.example.org", bucket = "files" }, 400);
            await Call("storage-configs?provider=" + provider, status: 400);
        }
    }

    [Fact]
    public async Task StorageCredentialsAndPrivateFileRoundTrip()
    {
        await Login();
        var original = (await Call("storage-configs?keyword=local-default"))["items"]![0]!;
        await Call("storage-configs/" + Id(original), status: 409, method: "DELETE");
        string secret = Guid.NewGuid().ToString("N");
        object Body(string key) => new { isDefault = false, status = 1, pathStyle = true, code = "east", name = "East", provider = "S3",
            endpoint = "https://storage.example.org", bucket = "files", accessKey = key, secretKey = key };
        var remote = await Call("storage-configs", Body(secret), 201);
        Assert.DoesNotContain(secret, remote.ToString());
        Assert.True(remote["hasCredentials"]!.GetValue<bool>());
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var remoteId = long.Parse(Id(remote));
        var stored = db.Main.Get<StorageConfig>(remoteId);
        Assert.NotEqual(secret, stored.AccessKey);
        Assert.NotEqual(secret, stored.SecretKey);
        await Call("storage-configs/" + remoteId, Body(""), method: "PUT");
        Assert.Equal(stored.SecretKey, db.Main.Get<StorageConfig>(remoteId).SecretKey);
        await Call("storage-configs/" + remoteId, method: "DELETE");
        await Call("storage-configs", new { isDefault = false, status = 1, pathStyle = true, name = "Invalid", code = "invalid", provider = "LOCAL", basePath = "../outside" }, 400);
        var row = await Call("storage-configs", new { status = 1, pathStyle = true, name = "Local", code = "archive", provider = "LOCAL",
            basePath = "archive", isDefault = true }, 201);
        var storagePath = "storage-configs/" + Id(row);
        Assert.True((await Call(storagePath + "/test", method: "POST"))["reachable"]!.GetValue<bool>());
        var first = Id(await CreateTenant(1));
        var second = Id(await CreateTenant(2));
        await Switch(first);
        var local = await Call("storage-configs", new { status = 1, pathStyle = true, name = "Local", code = "archive", provider = "LOCAL",
            basePath = "archive", isDefault = true }, 201);
        Assert.NotEqual(Id(row), Id(local));
        var bytes = Encoding.UTF8.GetBytes("Agenda");
        await UploadForm("files/upload", [], "empty.txt", "bizType", "office", 400);
        await UploadForm("files/upload", bytes, "../invalid.txt", "bizType", "office", 400);
        var file = await UploadForm("files/upload", bytes, "agenda.txt", "bizType", "office", 201);
        Assert.Null(file["storedKey"]);
        Assert.Equal(Id(local), file["storageConfigId"]!.ToString());
        var path = "files/" + Id(file);
        Assert.Equal(1, Number(await Call("files?bizType=office"), "total"));
        await Switch(second);
        await Call(path + "/download", status: 404);
        await Call(path, status: 404, method: "DELETE");
        await Switch(Store.System.ToString());
        await Call("storage-configs/" + Id(original), new { status = 1, pathStyle = true, name = "Local", code = "local-default", provider = "LOCAL",
            isDefault = true }, method: "PUT");
        await Call(storagePath, method: "DELETE");
        await Switch(first);
        using var stream = await api.GetAsync(path + "/download");
        Assert.Equal("attachment", stream.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(bytes, await stream.Content.ReadAsByteArrayAsync());
        await Call(path, method: "DELETE");
        await Call(path + "/download", status: 404);
        Assert.Single(Directory.GetFiles(Path.Combine(host.Root, "files", first, "archive")));
        await Call(path + "/purge", method: "DELETE");
        Assert.Empty(Directory.GetFiles(Path.Combine(host.Root, "files", first, "archive")));
    }
    [Fact]
    public async Task RuntimeLimitsAndConfigurationPermissions()
    {
        await Login();
        async Task Set(string code, string value)
        {
            var row = (await Call("parameters?keyword=" + code))["items"]![0]!;
            row["defaultValue"] = value;
            await Call("parameters/" + Id(row), row, method: "PUT");
        }
        await Set(ParameterService.MaxUpload, "1");
        await Set(ParameterService.PasswordMinimum, "36");
        try
        {
            var tenant = await CreateTenant();
            Assert.True(tenant["initialPassword"]!.ToString().Length >= 36);
            await Switch(Id(tenant));
            var size = await UploadForm("files/upload", new byte[1048577], "book.pdf", "bizType", "finance", 400);
            Assert.Equal("FILE_TOO_LARGE", size["code"]!.ToString());
            var error = await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "member", realName = "Member", initialPassword = host.Password }, 400);
            Assert.Equal(36, Number(error["details"]!, "min"));
            await Call("storage-configs");
            await Call("languages");
            await Call("parameters");
        }
        finally
        {
            await Switch(Store.System.ToString());
            await Set(ParameterService.MaxUpload, "10");
            await Set(ParameterService.PasswordMinimum, "8");
        }
    }
}
