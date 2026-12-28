using Microsoft.AspNetCore.Authorization;

/// <summary>当前租户品牌设置。</summary>
[Route("api/v1/site-settings")]
public sealed class SiteSettingsController(Access access, Database db, TenantFiles files) : Api
{
    private static SiteBranding ViewOf(Tenant t) => new(t.Title, t.ViceTitle, t.Logo, t.Watermark, t.Icp, t.Copyright, t.Version)
        { LoginBackground = t.LoginBackground };
    private void RequireWrite() => access.Require("settings.manage");

    /// <summary>查看本站品牌原值。</summary>
    [HttpGet]
    public Result<SiteBranding> Read()
    {
        if (!access.CanViewBranding) throw Fault.Denied();
        return Send(ViewOf(access.Tenant));
    }

    /// <summary>按版本保存本站品牌。</summary>
    [HttpPut]
    public Result<SiteBranding> Update(SiteBranding input)
    {
        RequireWrite();
        var tenant = access.Tenant;
        TenantService.ApplyBranding(tenant, input);
        tenant.LoginBackground = CheckBackground(input.LoginBackground, tenant.Id);
        return Send(ViewOf(db.Main.Save(tenant, input.Version)));
    }

    private const string BackgroundPath = "/api/v1/site-settings/login-background/";

    private string? CheckBackground(string? path, long tenantId)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var prefix = $"{BackgroundPath}{tenantId}-";
        if (!path.StartsWith(prefix, StringComparison.Ordinal) ||
            !long.TryParse(path.AsSpan(prefix.Length), out var id) || id <= 0 || path != prefix + id ||
            !access.Current.Rows<FileObject>().Any(f => f.Id == id && f.BizType == "SITE_BACKGROUND"
                && f.BizId == tenantId.ToString() && f.TrashedAt == null))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "loginBackground"));
        return path;
    }

    /// <summary>上传公开登录背景图，支持 5 MiB 以内的 PNG、JPEG 或 WebP。</summary>
    [HttpPost("login-background"), Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<Result<SiteBackground>> UploadBackground([FromForm] AvatarInput input, CancellationToken token)
    {
        var row = await SaveImage(input.File, "SITE_BACKGROUND", 5 * 1024 * 1024, token);
        return Send(new SiteBackground($"{BackgroundPath}{row.BizId}-{row.Id}", row.Id));
    }

    /// <summary>上传公开品牌图片，返回可填入品牌设置的地址。</summary>
    [HttpPost("logo"), Consumes("multipart/form-data"), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<Result<SiteLogo>> Upload([FromForm] AvatarInput input, CancellationToken token)
    {
        var row = await SaveImage(input.File, "SITE_LOGO", 2 * 1024 * 1024, token);
        return Send(new SiteLogo($"/api/v1/site-settings/logo/{row.BizId}-{row.Id}", row.Id));
    }

    private async Task<FileObject> SaveImage(IFormFile file, string kind, int limit, CancellationToken token)
    {
        RequireWrite();
        var expected = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp",
            _ => throw new Fault(ErrorCodes.FileNameInvalid)
        };
        if (file.ContentType != expected) throw new Fault(ErrorCodes.FileNameInvalid);
        await Profiles.CheckImage(file, token, limit);
        return await files.SaveObject(access.Current, file, kind, access.Tenant.Id.ToString(), token);
    }

    /// <summary>匿名读取指定租户公开上传的品牌图片。</summary>
    [AllowAnonymous, HttpGet("logo/{id}"), Produces("image/png", "image/jpeg", "image/webp")]
    public Task<FileStreamResult> Logo(string id, CancellationToken token) => OpenImage(id, "SITE_LOGO", token);

    /// <summary>匿名读取指定租户公开上传的登录背景图。</summary>
    [AllowAnonymous, HttpGet("login-background/{id}"), Produces("image/png", "image/jpeg", "image/webp")]
    public Task<FileStreamResult> Background(string id, CancellationToken token) => OpenImage(id, "SITE_BACKGROUND", token);

    private async Task<FileStreamResult> OpenImage(string id, string kind, CancellationToken token)
    {
        if (id.Split('-') is not [var owner, var file] || !long.TryParse(owner, out var tenantId) ||
            !long.TryParse(file, out var fileId) || tenantId <= 0 || fileId <= 0 || id != $"{tenantId}-{fileId}") throw Fault.Missing();
        var tenant = db.Main.Get<Tenant>(tenantId);
        if (tenant.Status != 1) throw Fault.Missing();
        var store = db.For(tenant);
        var row = store.Get<FileObject>(fileId);
        if (row.BizType != kind || row.BizId != owner || row.TrashedAt != null) throw Fault.Missing();
        var stream = files.Open(store, row).Stream;
        try
        {
            var header = new byte[12];
            await stream.ReadExactlyAsync(header, token);
            ProfileRules.CheckAvatar(row.ContentType, header);
            stream.Position = 0;
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(stream, row.ContentType);
        }
        catch { await stream.DisposeAsync(); throw; }
    }
}
