using LuXiu.Core;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public partial class ApiTests
{
    [Theory]
    [InlineData("PLAIN", "HTML")]
    [InlineData("HTML", "PLAIN")]
    public async Task ExistingNoticeKeepsFormatWhenNewDraftDefaultChanges(string original, string next)
    {
        await NewOwner();
        await OverridePolicy("notice.content_format", original);
        const string text = "<p>One & two</p>\n<literal>Three</literal>";
        var input = new { noticeType = "ADMIN", priority = "NORMAL", title = "Plan", content = text, audienceType = "ALL" };
        var draft = await Call("notices", input, 201);
        var path = "notices/" + Id(draft);
        var body = draft["content"]!.ToString();
        if (original == "PLAIN") Assert.Equal(text, body);
        else Assert.DoesNotContain("<literal>", body);

        await OverridePolicy("notice.content_format", next);
        Assert.Equal(next, (await Call("notices/preview", input))["contentFormat"]!.ToString());
        Assert.Equal(next, (await Call("notices", input, 201))["contentFormat"]!.ToString());
        var edit = new { input.noticeType, input.priority, input.title, content = body, input.audienceType,
            version = Number(draft, "version"), contentVersion = Number(draft, "contentVersion") };
        var preview = await Call(path + "/preview", edit);
        var saved = await Call(path, edit, method: "PUT");
        foreach (var result in new[] { preview, saved, await Call(path) })
        {
            Assert.Equal(original, result["contentFormat"]!.ToString());
            Assert.Equal(body, result["content"]!.ToString());
            Assert.Equal(edit.contentVersion, Number(result, "contentVersion"));
        }

        saved["contentFormat"] = "INVALID";
        await Call(path + "/preview", saved, 400);
        saved["contentFormat"] = next;
        var changed = await Call(path, saved, method: "PUT");
        Assert.Equal(next, changed["contentFormat"]!.ToString());
        Assert.Equal(edit.contentVersion + 1, Number(changed, "contentVersion"));
        if (next == "HTML") Assert.DoesNotContain("<literal>", changed["content"]!.ToString());
    }

    [Fact]
    public async Task RichNoticeKeepsOnlySingleParagraphOrHeadingAlignment()
    {
        await NewOwner();
        await OverridePolicy("notice.content_format", "HTML");
        const string content = """
            <p style=" Text-Align : CENTER; " onclick="bad()">a</p><h1 style="text-align:left">b</h1><h2 style="text-align:right;">c</h2><h3 style="text-align:center">d</h3><h4 style="text-align:right">e</h4><span style="text-align:left">f</span><p style="text-align:justify">g</p><p style="text-align:right;color:red">h</p><p style="text-align:left;background:url(javascript:bad)">i</p>
            """;
        var result = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "Align",
            content, audienceType = "ALL" }, 201);
        Assert.Equal("""
            <p style="text-align: center">a</p><h1 style="text-align: left">b</h1><h2 style="text-align: right">c</h2><h3 style="text-align: center">d</h3><h4 style="text-align: right">e</h4><span>f</span><p>g</p><p>h</p><p>i</p>
            """, result["content"]!.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RecycleRestoresExactObjectAndPurgesMetadata(int kind)
    {
        var tenantId = Id(await NewOwner(kind));
        await OverridePolicy("file.recycle_days", "2");
        await OverridePolicy("file.blocked_extensions", ".exe,cmd");
        var limits = await Call("files/limits");
        Assert.Equal(2, Number(limits, "recycleDays"));
        await UploadForm("files/upload", [1], "a.EXE", "bizType", "memo", 400);
        var bytes = Encoding.UTF8.GetBytes("Agenda");
        var first = Id(await UploadForm("files/upload", bytes, "a.txt", "bizType", "memo", 201));
        var second = Id(await UploadForm("files/upload", bytes, "b.txt", "bizType", "memo", 201));
        var path = "files/" + first;
        await Call(path, new { description = "Original", tags = new[] { "A", "A" }, visibility = "PRIVATE", version = 0 }, method: "PUT");
        await Call(path, new { description = "Old", version = 0 }, 409, "PUT");
        await Call(path + "/purge", status: 404, method: "DELETE");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(tenantId)));
        var obj = store.Get<FileObject>(long.Parse(first));
        var physical = scope.ServiceProvider.GetRequiredService<LocalFileService>().Resolve(store.TenantId, obj.StoredKey);
        await Call(path, method: "DELETE");
        Assert.Equal(bytes, File.ReadAllBytes(physical));
        await Call(path + "/download", status: 404);
        await Call(path + "/preview", status: 404);
        var batch = new { ids = new[] { first, second } };
        await Call("files/trash/restore", batch, 404);
        Assert.Equal(1, Number(await Call("files/trash"), "total"));
        await Call("files/" + second, method: "DELETE");
        await Call("files/trash/restore", batch);
        var detail = await Call(path);
        Assert.Equal("Original", detail["description"]!.ToString());
        Assert.Equal("PRIVATE", detail["visibility"]!.ToString());
        Assert.Single(detail["tags"]!.AsArray());
        Assert.Equal(bytes, await api.GetByteArrayAsync(path + "/download"));
        await Call(path, method: "DELETE");
        await Call(path + "/restore", method: "POST");
        await Call(path, method: "DELETE");
        await Call("files/" + second, method: "DELETE");
        await Call("files/trash/purge", batch, method: "DELETE");
        Assert.False(File.Exists(physical));
        Assert.False(store.Rows<FileObject>().Any(f => f.Id == obj.Id));
        Assert.Equal(0, Number(await Call("files/trash"), "total"));
    }

    [Fact]
    public async Task FileTransferChecksBothDepartmentsAndReplacesOwner()
    {
        var tenantId = Id(await NewOwner());
        var admin = api.DefaultRequestHeaders.Authorization;
        var first = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "east", name = "East" }, 201));
        var other = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "west", name = "West" }, 201));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "local", name = "Local", dataScope = 3,
            permissionCodes = new[] { "file.manage", "file.transfer", "file.view" } }, 201));
        async Task<string> Add(string account, string orgId) => Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account,
            realName = account, orgId, roleIds = new[] { role }, initialPassword = host.Password }, 201));
        await Add("owner1", first);
        var dest = await Add("owner2", other);
        async Task Use(string account) => Token(await Call("auth/login", new { tenantId, account, password = host.Password }));
        await Use("owner1");
        var east = api.DefaultRequestHeaders.Authorization;
        var row = await UploadForm("files/upload", [1,2], "data.bin", "bizType", "daily", 201);
        var path = "files/" + Id(row);
        var transfer = new { ownerUserId = dest, orgId = other, version = 0 };
        await Call(path + "/transfer", transfer, 403, "PUT");
        await Call(path + "/preview", status: 415);
        api.DefaultRequestHeaders.Authorization = admin;
        Assert.Equal(dest, (await Call(path + "/transfer", transfer, method: "PUT"))["ownerUserId"]!.ToString());
        api.DefaultRequestHeaders.Authorization = east;
        await Call(path, status: 404);
        await Call(path, status: 404, method: "DELETE");
        await Use("owner2");
        Assert.Equal(1, Number(await Call("files"), "total"));
        await Call(path, method: "DELETE");
        var west = api.DefaultRequestHeaders.Authorization;
        api.DefaultRequestHeaders.Authorization = east;
        await Call(path + "/restore", status: 404, method: "POST");
        await Call(path + "/purge", status: 404, method: "DELETE");
        api.DefaultRequestHeaders.Authorization = west;
        await Call(path + "/restore", method: "POST");
    }

    [Fact]
    public async Task DraftPreviewAndReadAccounting()
    {
        var tenantId = Id(await NewOwner(2));
        var admin = api.DefaultRequestHeaders.Authorization;
        foreach (var contentFormat in new[] { "PLAIN", "HTML" })
        {
            var saved = await Call("notices/draft-defaults", new { publishMode = "DIRECT", receiptMode = "MANUAL", contentFormat }, method: "PUT");
            Assert.Equal(contentFormat, saved["contentFormat"]!.ToString());
            var parameter = (await Call("parameters?keyword=notice.content_format"))["items"]![0]!;
            Assert.Equal(contentFormat, parameter["defaultValue"]!.ToString());
        }
        await Call("notices/draft-defaults", new { publishMode = "DIRECT", receiptMode = "MANUAL", contentFormat = "OTHER" }, 400, "PUT");
        await Call("notices/draft-defaults", new { publishMode = "APPROVAL", receiptMode = "BAD", contentFormat = "PLAIN" }, 400, "PUT");
        Assert.Equal("DIRECT", (await Call("notices/draft-defaults"))["publishMode"]!.ToString());
        var orgId = Id(await Call("orgs", new { parentId = 0L, orgType = "301", status = 1, sortNo = 0, code = "lab", name = "Department" }, 201));
        var role = Id(await Call("roles", new { sortNo = 0, status = 1, code = "reader", name = "Reader", dataScope = 4 }, 201));
        var person = Id(await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "recipient", realName = "Employee", orgId,
            roleIds = new[] { role }, initialPassword = host.Password }, 201));
        var text = "<p>" + new string('a', 82000) + "</p><script>unsafe()</script>";
        var input = new { noticeType = "ADMIN", priority = "NORMAL", title = "Plan", content = text, audienceType = "ROLE", audienceIds = new[] { role } };
        var preview = await Call("notices/preview", input);
        Assert.DoesNotContain("unsafe", preview["content"]!.ToString());
        Assert.Equal("HTML", preview["contentFormat"]!.ToString());
        Assert.Equal("MANUAL", preview["receiptMode"]!.ToString());
        Assert.Equal(0, Number(await Call("notices"), "total"));
        var draft = await Call("notices", input, 201);
        var path = "notices/" + Id(draft);
        await Call(path + "/preview", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Changed", content = "Preview", contentFormat = "PLAIN", version = 0 });
        var translations = await Call(path + "/translations", new { version = 0, contentVersion = 1,
            translations = new[] { new { langCode = "en-US", title = "Plan EN", content = text } } }, method: "PUT");
        var impact = await Call(path + "/publish-preview");
        Assert.Equal("Plan", impact["notice"]!["title"]!.ToString());
        Assert.Equal(1, Number(impact, "recipientCount"));
        Assert.Equal(person, Id(impact["recipients"]![0]!));
        Assert.Equal(role, Id(impact["roles"]![0]!));
        Assert.Equal(orgId, Id(impact["departments"]![0]!));
        Assert.True(Number(impact, "excludedCount") > 0);
        await Call(path + "/publish", Revision(translations));
        Assert.Equal(1, Number(await Call(path + "/manage"), "unreadCount"));
        await Call("notices/mine/" + Id(draft), status: 404);
        Token(await Call("auth/login", new { tenantId, account = "recipient", password = host.Password }));
        Language("en-US");
        await Call(path + "/manage", status: 403);
        Assert.Equal(1, Number(await Call("notices/mine/unread-count"), "unreadCount"));
        var received = await Call("notices/mine/" + Id(draft));
        Assert.Equal("Plan EN", received["title"]!.ToString());
        Assert.DoesNotContain("unsafe", received["content"]!.ToString());
        Assert.True(received["content"]!.ToString().Length > 80000);
        Assert.True(received["read"]!.GetValue<bool>());
        Assert.False(received["confirmed"]!.GetValue<bool>());
        Assert.Equal(0, Number(await Call("notices/mine/unread-count"), "unreadCount"));
        await Call(path + "/confirm-receipt", method: "POST");
        Assert.Equal(0, Number(await Call("notices/mine/unread-count"), "pendingReceiptCount"));
        api.DefaultRequestHeaders.Authorization = admin;
        Assert.Equal(1, Number(await Call(path + "/manage"), "readCount"));
    }

    [Fact]
    public async Task AttachmentOrderPreviewAndSource()
    {
        var tenantId = Id(await NewOwner());
        var admin = api.DefaultRequestHeaders.Authorization;
        var first = Id(await UploadForm("files/upload", Encoding.UTF8.GetBytes("Notes"), "a.txt", "bizType", "NOTICE_ATTACHMENT", 201));
        var second = Id(await UploadForm("files/upload", Encoding.UTF8.GetBytes("%PDF-1.7"), "b.pdf", "bizType", "meeting", 201));
        var input = new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Plan", content = "Summary", attachmentFileIds = new[] { second, first } };
        await OverridePolicy("notice.attachment_source", "DIRECT");
        await Call("notices/preview", input, 403);
        await OverridePolicy("notice.attachment_source", "LIBRARY");
        await Call("notices/preview", input, 403);
        await OverridePolicy("notice.attachment_source", "BOTH");
        var draft = await Call("notices", input, 201);
        var path = "notices/" + Id(draft);
        Assert.Equal(second, Id((await Call(path))["attachments"]![0]!));
        var edited = await Call(path, new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", input.title, input.content, attachmentFileIds = new[] { first, second }, version = 0 }, method: "PUT");
        Assert.Equal(2, Number(edited, "contentVersion"));
        await Call(path + "/publish", Revision(draft), 409);
        var published = await Call(path + "/publish", Revision(edited));
        Assert.Equal(first, Id((await Call(path))["attachments"]![0]!));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "receiver", realName = "Person", initialPassword = host.Password }, 201);
        Token(await Call("auth/login", new { account = "receiver", tenantId, password = host.Password }));
        await Call("files/" + second + "/preview", status: 403);
        var attachment = path + "/attachments/";
        foreach (var (id, type) in new[] { (first, "text/plain"), (second, "application/pdf") })
        {
            using var inline = await api.GetAsync(attachment + id + "/preview");
            Assert.Equal("inline", inline.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal(type, inline.Content.Headers.ContentType!.MediaType);
            Assert.Equal("nosniff", inline.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.NotEmpty(await api.GetByteArrayAsync(attachment + id + "/download"));
        }
        var reader = api.DefaultRequestHeaders.Authorization;
        api.DefaultRequestHeaders.Authorization = admin;
        await Call(path + "/withdraw", Revision(published));
        api.DefaultRequestHeaders.Authorization = reader;
        await Call(attachment + first + "/preview", status: 404);
    }

    [Fact]
    public async Task ExpiredFilesArePurgedWithoutTouchingOtherTenants()
    {
        await Login();
        var first = Id(await CreateTenant(1));
        var second = Id(await CreateTenant(2));
        await Switch(first);
        var file = Id(await UploadForm("files/upload", [1], "a.txt", "bizType", "memo", 201));
        var path = "files/" + file;
        await Call(path, method: "DELETE");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Database>();
        var store = db.For(db.Main.Get<Tenant>(long.Parse(first)));
        var row = store.Get<FileObject>(long.Parse(file));
        var physical = scope.ServiceProvider.GetRequiredService<LocalFileService>().Resolve(store.TenantId, row.StoredKey);
        row.PurgeAt = DateTime.UtcNow.AddMinutes(-1);
        store.Save(row, row.Version);
        await Call(path + "/restore", status: 409, method: "POST");
        await Switch(second);
        await Call(path + "/purge", status: 404, method: "DELETE");
        var live = Id(await UploadForm("files/upload", [2], "a.txt", "bizType", "memo", 201));
        await Call("files/" + live, method: "DELETE");
        await Switch(first);
        var task = (await Call("ops/tasks?keyword=file_purge"))["items"]![0]!;
        await Call("ops/tasks/" + Id(task) + "/trigger", method: "POST");
        Assert.False(File.Exists(physical));
        Assert.False(store.Rows<FileObject>().Any(x => x.Id == row.Id));
        await Switch(second);
        await Call("files/" + live + "/restore", method: "POST");
    }

    [Fact]
    public async Task ManagementScopeDoesNotHidePersonalNoticesOrExposeDrafts()
    {
        var tenantId = Id(await NewOwner());
        var roleId = Id(await Call("roles", new { sortNo = 0, status = 1, code = "auditor", name = "Auditor", dataScope = 4,
            permissionCodes = new[] { "notice.view", "notice.publish" } }, 201));
        await Call("users", new { status = 1, employeeStatus = "ACTIVE", employmentType = "FULL_TIME", sortNo = 0, posId = await CreatePosition(), account = "limited", realName = "Auditor", initialPassword = host.Password, roleIds = new[] { roleId } }, 201);
        await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Unpublished", content = "Content" }, 201);
        var draft = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", audienceType = "ALL", title = "Public", content = "Content", receiptMode = "AUTO" }, 201);
        var path = "notices/" + Id(draft);
        var admin = api.DefaultRequestHeaders.Authorization;
        Token(await Call("auth/login", new { tenantId, account = "limited", password = host.Password }));
        var viewer = api.DefaultRequestHeaders.Authorization;
        await Call(path + "/publish-preview", status: 403);
        await Call(path, status: 403);
        api.DefaultRequestHeaders.Authorization = admin;
        await Call(path + "/publish", Revision(draft));
        api.DefaultRequestHeaders.Authorization = viewer;
        Assert.Equal(0, Number(await Call("notices"), "total"));
        Assert.Equal(1, Number(await Call("notices/mine"), "total"));
        await Call(path + "/manage", status: 403);
        var mine = await Call("notices/mine/" + Id(draft));
        Assert.True(mine["confirmed"]!.GetValue<bool>());
    }
}
