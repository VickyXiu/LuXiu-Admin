namespace LuXiu.Core;

/// <summary>宿主及企业品牌配置、图片归属和媒体校验。</summary>
public sealed class SiteSettingService(Access access, Database db, FileService files)
{
    private static SiteBranding ViewOf(IWorkspace t) => new(t.Title, t.ViceTitle, t.Logo, t.Watermark, t.Icp, t.Copyright, t.Version)
        { LoginBackground = t.LoginBackground };
    private void RequireWrite() => access.Require("settings.manage");

    /// <summary>查看本站品牌原值。</summary>
    public SiteBranding Read()
    {
        if (!access.CanViewBranding) throw Fault.Denied();
        return ViewOf(access.Tenant);
    }

    /// <summary>按版本保存本站品牌。</summary>
    public SiteBranding Update(SiteBranding input)
    {
        RequireWrite();
        var tenant = access.Tenant;
        TenantService.ApplyBranding(tenant, input);
        tenant.LoginBackground = CheckBackground(input.LoginBackground, tenant.Id);
        if (tenant is Tenant enterprise) db.Main.Save(enterprise, input.Version);
        else db.Main.Save((SystemBranding)tenant, input.Version);
        return ViewOf(tenant);
    }

    private const string BackgroundPath = "/api/v1/site-settings/login-background/";

    private string? CheckBackground(string? path, long tenantId)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var prefix = $"{BackgroundPath}{tenantId}-";
        if (!path.StartsWith(prefix, StringComparison.Ordinal) ||
            !long.TryParse(path.AsSpan(prefix.Length), out var id) || id <= 0 || path != prefix + id ||
            !files.HasSiteBackground(id, tenantId))
            throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "loginBackground"));
        return path;
    }

    /// <summary>上传公开登录背景图，支持 5 MiB 以内的 PNG、JPEG 或 WebP。</summary>
    public async Task<SiteBackground> UploadBackground(AvatarInput input, CancellationToken token)
    {
        var row = await SaveImage(input.File, "SITE_BACKGROUND", 5 * 1024 * 1024, token);
        return new SiteBackground($"{BackgroundPath}{row.BizId}-{row.Id}", row.Id);
    }

    /// <summary>上传公开品牌图片，返回可填入品牌设置的地址。</summary>
    public async Task<SiteLogo> Upload(AvatarInput input, CancellationToken token)
    {
        var row = await SaveImage(input.File, "SITE_LOGO", 2 * 1024 * 1024, token);
        return new SiteLogo($"/api/v1/site-settings/logo/{row.BizId}-{row.Id}", row.Id);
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
        await ProfileService.CheckImage(file, token, limit);
        return await files.SaveObject(access.Current, file, kind, access.Tenant.Id.ToString(), token);
    }

    /// <summary>匿名读取指定租户公开上传的品牌图片。</summary>
    public Task<FileStreamResult> Logo(string id, CancellationToken token) => OpenImage(id, "SITE_LOGO", token);

    /// <summary>匿名读取指定租户公开上传的登录背景图。</summary>
    public Task<FileStreamResult> Background(string id, CancellationToken token) => OpenImage(id, "SITE_BACKGROUND", token);

    private async Task<FileStreamResult> OpenImage(string id, string kind, CancellationToken token)
    {
        if (id.Split('-') is not [var owner, var file] || !long.TryParse(owner, out var tenantId) ||
            !long.TryParse(file, out var fileId) || tenantId < 0 || fileId <= 0 || id != $"{tenantId}-{fileId}") throw Fault.Missing();
        var tenant = db.Workspace(tenantId);
        if (tenant.Status != 1) throw Fault.Missing();
        var (stream, contentType) = await files.OpenSiteImage(db.For(tenant), fileId, kind, owner, token);
        try
        {
            var header = new byte[12];
            await stream.ReadExactlyAsync(header, token);
            ProfileRules.CheckAvatar(contentType, header);
            stream.Position = 0;
            return new FileStreamResult(stream, contentType);
        }
        catch { await stream.DisposeAsync(); throw; }
    }
}
