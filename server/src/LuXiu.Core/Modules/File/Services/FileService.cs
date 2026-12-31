using System.Security.Cryptography;

namespace LuXiu.Core;

/// <summary>租户文件与业务关联。</summary>
public sealed class FileService(Access access, LocalFileService storage, S3ObjectService objects, IEventPublisher events, ParameterService settings, IEnumerable<IFileReference> references,
    Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Features.FormOptions> forms, TimeProvider clock)
{
    private Store Current => access.Current;

    private string Action(string requested) => access.Permissions.Contains(requested) ? requested : "file.manage";

    private ISugarQueryable<FileObject> Visible(string action, bool trash)
    {
        var rows = Current.Rows<FileObject>().Where(f => f.BizType != "AVATAR" && f.BizType != "SITE_LOGO" && f.BizType != "SITE_BACKGROUND" && f.BizType != "OA_EVIDENCE")
            .WhereIF(trash, f => f.TrashedAt != null).WhereIF(!trash, f => f.TrashedAt == null);
        if (access.VisibleOrgs(action) is { } range)
        {
            var ids = range.ToArray();
            var owner = access.IncludesSelf(action) ? access.User.Id : -1;
            rows = rows.Where(f => ids.Contains(f.OrgId) || (f.OwnerUserId ?? f.CreatedBy) == owner);
        }
        if (!access.Admin)
        {
            var uid = access.User.Id;
            var org = access.User.OrgId;
            rows = rows.Where(f => f.Visibility == null || f.Visibility == "SCOPE" ||
                (f.OwnerUserId ?? f.CreatedBy) == uid || (f.Visibility == "ORG" && org > 0 && f.OrgId == org));
        }
        return rows;
    }

    /// <summary>在授权范围内分页读取活动文件或回收站，头像不在文件库显示。</summary>
    public Page<FileObject> List(Query query, string? bizType, bool trash = false, long? orgId = null, long? ownerUserId = null)
    {
        var key = query.Text;
        query.SortOrder ??= "desc";
        var rows = Visible("file.view", trash).WhereIF(!string.IsNullOrEmpty(bizType), f => f.BizType == bizType)
            .WhereIF(orgId.HasValue, f => f.OrgId == orgId)
            .WhereIF(ownerUserId.HasValue, f => (f.OwnerUserId ?? f.CreatedBy) == ownerUserId)
            .WhereIF(key != "", f => f.OriginalName.Contains(key) || f.Description!.Contains(key));
        var result = query.Read(rows);
        foreach (var file in result.Items) RestrictPreview(file);
        return result;
    }

    /// <summary>合并请求体限制、全局上限和租户扩展名策略。</summary>
    public FileLimits Limits()
    {
        string[] Extensions(string code) => settings.Policy(code).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.TrimStart('.').ToLowerInvariant()).Distinct().ToArray();
        return new((int)Math.Min(forms.Value.MultipartBodyLengthLimit, settings.MaxFileBytes()),
            Extensions("file.allowed_extensions"), Extensions("file.blocked_extensions"),
            FilePreviewService.Allowed(settings), int.Parse(settings.Policy("file.recycle_days")));
    }

    /// <summary>校验文件相关输入。</summary>
    public static void Check(IFormFile file, int max)
    {
        if (file.Length <= 0) throw new Fault(ErrorCodes.FileEmpty);
        if (file.Length > max) throw new Fault(ErrorCodes.FileTooLarge, ("max", max));
        var name = file.FileName;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Contains("..") || name.EndsWith('.') ||
            name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)))
            throw new Fault(ErrorCodes.FileNameInvalid);
    }

    /// <summary>保存文件内容及元数据。</summary>
    public Task<FileObject> Upload(IFormFile file, string? bizType, string? bizId, CancellationToken cancellation)
    {
        access.CheckRow(Action("file.upload"), access.User.OrgId, access.User.Id);
        CheckUpload(file);
        return SaveObject(Current, file, PublicType(bizType), bizId, cancellation);
    }

    /// <summary>当前待办完成授权后上传的专用佐证，不向公共文件库公开。</summary>
    public Task<FileObject> UploadApprovalEvidence(IFormFile file, long taskId, CancellationToken cancellation)
    {
        access.Require("oa.task.approve");
        CheckUpload(file);
        return SaveObject(Current, file, "OA_EVIDENCE", taskId.ToString(), cancellation);
    }

    private void CheckUpload(IFormFile file)
    {
        var rules = Limits();
        Check(file, rules.MaxFileBytes);
        var extension = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();
        if (rules.BlockedExtensions.Contains(extension) || rules.AllowedExtensions.Length > 0 && !rules.AllowedExtensions.Contains(extension))
            throw new Fault(ErrorCodes.FileNameInvalid);
    }

    internal static string PublicType(string? type)
    {
        var name = Optional(type, 64);
        return name.Equals("AVATAR", StringComparison.OrdinalIgnoreCase) || name.Equals("SITE_LOGO", StringComparison.OrdinalIgnoreCase)
            || name.Equals("SITE_BACKGROUND", StringComparison.OrdinalIgnoreCase)
            || name.Equals("OA_EVIDENCE", StringComparison.OrdinalIgnoreCase) ? throw Fault.Denied() : name;
    }

    /// <summary>读取当前租户可见的非回收站文件，可限定具体操作。</summary>
    public FileObject PublicFile(long id, string action = "file.view") =>
        RestrictPreview(Visible(action, false).First(f => f.Id == id) ?? throw Fault.Missing());

    private FileObject RestrictPreview(FileObject row)
    {
        row.CanPreview = row.TrashedAt == null && row.PreviewType != null && FilePreviewService.Allowed(settings).Contains(row.PreviewType);
        return row;
    }

    /// <summary>区分文件库选择与作者直接上传的附件，校验来源和逐操作数据范围。</summary>
    public void CheckAttachment(long id, string source)
    {
        var row = PublicFile(id);
        if (row.BizType == "NOTICE_ATTACHMENT")
        {
            if (source == "LIBRARY" || row.CreatedBy != access.User.Id ||
                !access.Permissions.Overlaps(["file.manage", "file.upload"])) throw Fault.Denied();
            access.CheckRow(Action("file.upload"), row.OrgId, row.OwnerUserId ?? row.CreatedBy);
        }
        else if (source == "DIRECT" || !access.DirectGrant("file.view") && !access.DirectGrant("file.manage")) throw Fault.Denied();
    }

    /// <summary>转交操作同时校验原记录和目标归属。</summary>
    public FileObject Transfer(long id, FileTransfer input)
    {
        var action = Action("file.transfer");
        var row = PublicFile(id, action);
        if (input.OwnerUserId == null && input.OrgId == null) throw new Fault(ErrorCodes.FileTransferInvalid);
        User? target = null;
        if (input.OwnerUserId is long uid)
        {
            target = Current.Rows<User>().First(u => u.Id == uid && u.Status == 1) ?? throw new Fault(ErrorCodes.FileTransferInvalid);
            access.CheckRow(action, target.OrgId, target.Id);
        }
        var orgId = input.OrgId ?? target?.OrgId ?? row.OrgId;
        if (orgId is > 0 && !Current.Rows<Organization>().Any(o => o.Id == orgId && o.Status == 1) ||
            input.OrgId is <= 0) throw new Fault(ErrorCodes.FileTransferInvalid);
        if (input.OrgId.HasValue && access.VisibleOrgs(action) is { } range && !range.Contains(input.OrgId.Value))
            throw Fault.Denied();
        row.OrgId = orgId;
        row.OwnerUserId = target?.Id ?? row.OwnerUserId ?? row.CreatedBy;
        return Current.Save(row, input.Version);
    }

    internal async Task<FileObject> SaveObject(Store store, IFormFile file, string? bizType, string? bizId, CancellationToken cancellation)
    {
        var max = settings.MaxFileBytes();
        Check(file, max);
        var config = store.Rows<StorageConfig>().First(s => s.IsDefault && s.Status == 1)
            ?? throw new Fault(ErrorCodes.StorageUnavailable);
        // 将租户及上传时的前缀固定在对象键中，切换默认存储不会改变既有文件的定位。
        var key = string.Join('/', new[] { store.TenantId.ToString(), config.RelativeRoot, Guid.NewGuid().ToString("N") }.Where(p => p != ""));
        var row = new FileObject { OrgId = access.User.OrgId, OwnerUserId = access.User.Id, Visibility = "SCOPE", StorageConfigId = config.Id, OriginalName = file.FileName, StoredKey = key,
            ContentType = Optional(file.ContentType, 128), BizType = Optional(bizType, 64), BizId = Optional(bizId, 64) };
        var path = config.Provider == "LOCAL" ? storage.Resolve(store.Owner, key, true) : null;
        bool saved = false, created = false;
        try
        {
            await using var source = file.OpenReadStream();
            await using var buffered = source.CanSeek ? null :
                new Microsoft.AspNetCore.WebUtilities.FileBufferingReadStream(source, 64 * 1024, max, Path.GetTempPath);
            var input = (Stream?)buffered ?? source;
            var hash = await SHA256.HashDataAsync(input, cancellation);
            if (input.Length == 0) throw new Fault(ErrorCodes.FileEmpty);
            if (input.Length > max) throw new Fault(ErrorCodes.FileTooLarge, ("max", max));
            row.SizeBytes = checked((int)input.Length);
            row.Sha256 = Convert.ToHexStringLower(hash);
            input.Position = 0;
            row.PreviewType = FilePreviewService.Detect(input, row.OriginalName);
            if (path == null)
            {
                await objects.Put(config, key, input, cancellation);
                created = true;
            }
            else
            {
                await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
                created = true;
                await input.CopyToAsync(output, cancellation);
            }
            store.Atomic(() =>
            {
                // 上传不占用数据库锁。提交前锁定并重新校验所选配置，和配置修改、删除互斥。
                store.Db.Updateable<StorageConfig>().SetColumns(s => s.Version == s.Version)
                    .Where(s => s.TenantId == store.Owner && s.Id == config.Id).ExecuteCommand();
                if (!store.Rows<StorageConfig>().Any(s => s.Id == config.Id && s.Version == config.Version && s.Status == 1))
                    throw Fault.Conflict();
                return store.Add(row);
            });
            saved = true;
            return RestrictPreview(row);
        }
        finally
        {
            if (created && !saved)
            {
                if (path != null) File.Delete(path);
                else await objects.Delete(config, key, CancellationToken.None);
            }
        }
    }

    /// <summary>读取文件用于下载或受控预览。</summary>
    public Task<(Stream Stream, string Name)> Download(long id, CancellationToken token, bool seek = false)
    {
        var action = access.Permissions.Contains("file.download") ? "file.download" : "file.view";
        if (action == "file.view" && !access.DirectGrant("file.view") && !access.DirectGrant("file.manage"))
            throw Fault.Denied();
        return Open(Current, PublicFile(id, action), token, seek);
    }

    /// <summary>打开已由业务模块鉴权的文件，下载按流传输，需要检查内容时按限定长度缓冲。</summary>
    public async Task<(Stream Stream, string Name)> Open(Store store, FileObject row, CancellationToken token, bool seek = false)
    {
        if (row.TenantId != store.Owner || row.TrashedAt != null) throw Fault.Missing();
        var config = store.Get<StorageConfig>(row.StorageConfigId);
        LocalFileService.CheckKey(store.Owner, row.StoredKey);
        if (config.Provider != "LOCAL") return (await objects.Read(config, row, seek, token), row.OriginalName);
        var path = storage.Resolve(store.Owner, row.StoredKey);
        if (!File.Exists(path)) throw Fault.Missing();
        return (File.OpenRead(path), row.OriginalName);
    }

    /// <summary>只登记回收站状态，保留原对象及业务属性。</summary>
    public void Delete(long id)
    {
        var days = int.Parse(settings.Policy("file.recycle_days"));
        var now = clock.GetUtcNow().UtcDateTime;
        Current.Atomic(() =>
        {
            LockFiles(Current, [id]);
            var row = PublicFile(id, Action("file.delete"));
            if (references.Any(r => r.InUse(Current, id))) throw new Fault(ErrorCodes.FileReferenced);
            row.TrashedAt = now;
            row.PurgeAt = days >= (DateTime.MaxValue - now).TotalDays ? DateTime.MaxValue : now.AddDays(days);
            return Current.Save(row, row.Version);
        });
    }

    private static long[] Selected(long[] ids) => ids is { Length: > 0 and <= 100 }
        ? ids.Distinct().Order().ToArray() : throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "ids"));

    private List<FileObject> Trashed(long[] ids, string action)
    {
        LockFiles(Current, ids);
        var rows = Visible(Action(action), true).Where(x => ids.Contains(x.Id)).ToList();
        if (rows.Count != ids.Length) throw Fault.Missing();
        return rows;
    }

    /// <summary>在一个事务内恢复所选对象，不复制或移动文件。</summary>
    public int Restore(long[] input) => Current.Atomic(() =>
    {
        var rows = Trashed(Selected(input), "file.restore");
        foreach (var row in rows)
        {
            if (row.PurgeAt <= clock.GetUtcNow().UtcDateTime) throw new Fault(ErrorCodes.FileTrashExpired);
            var config = Current.Get<StorageConfig>(row.StorageConfigId);
            if (config.Provider == "LOCAL")
            {
                if (!File.Exists(storage.Resolve(Current.Owner, row.StoredKey))) throw Fault.Missing();
            }
            else
            {
                LocalFileService.CheckKey(Current.Owner, row.StoredKey);
                objects.CheckExists(config, row.StoredKey, CancellationToken.None).GetAwaiter().GetResult();
            }
            row.TrashedAt = row.PurgeAt = null;
            Current.Save(row, row.Version);
        }
        return rows.Count;
    });

    /// <summary>永久移除回收站文件及元数据。</summary>
    public int Purge(long[] input) => PurgeRows(Current, Selected(input), null);

    internal void PurgeDue(Store store, DateTime now, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var ids = store.Rows<FileObject>().Where(f => f.TrashedAt != null && f.PurgeAt <= now && f.BizType != "AVATAR")
                .OrderBy(f => f.Id).Take(100).Select(f => f.Id).ToArray();
            if (ids.Length == 0) return;
            PurgeRows(store, ids, now);
        }
    }

    private int PurgeRows(Store store, long[] ids, DateTime? due)
    {
        var staged = new List<(string Path, string Temp)>();
        int result;
        try
        {
            result = store.Atomic(() =>
            {
                List<FileObject> rows;
                if (due == null) rows = Trashed(ids, "file.purge");
                else
                {
                    LockFiles(store, ids);
                    rows = store.Rows<FileObject>().Where(f => ids.Contains(f.Id) && f.TrashedAt != null &&
                        f.PurgeAt <= due && f.BizType != "AVATAR").ToList();
                }
                foreach (var row in rows)
                {
                    if (references.Any(r => r.InUse(store, row.Id))) throw new Fault(ErrorCodes.FileReferenced);
                    if (QueueRemoteDelete(store, row)) continue;
                    var path = storage.Resolve(store.TenantId, row.StoredKey);
                    if (File.Exists(path))
                    {
                        var temp = path + ".deleting";
                        File.Move(path, temp);
                        staged.Add((path, temp));
                    }
                    if (store.Db.Deleteable<FileObject>().Where(f => f.TenantId == store.TenantId && f.Id == row.Id &&
                        f.Version == row.Version && f.TrashedAt != null).ExecuteCommand() != 1) throw Fault.Conflict();
                }
                return rows.Count;
            });
        }
        catch
        {
            foreach (var (path, temp) in staged) File.Move(temp, path);
            throw;
        }
        foreach (var (_, temp) in staged) File.Delete(temp);
        return result;
    }

    private bool QueueRemoteDelete(Store store, FileObject row)
    {
        if (store.Get<StorageConfig>(row.StorageConfigId).Provider == "LOCAL") return false;
        LocalFileService.CheckKey(store.Owner, row.StoredKey);
        row.TrashedAt ??= clock.GetUtcNow().UtcDateTime;
        store.Remove(row);
        events.Publish(store, new RemoveStoredObject(row.Id));
        return true;
    }

    internal void RemoveObject(Store store, long id)
    {
        var row = store.Get<FileObject>(id);
        if (row.TenantId != store.TenantId || row.TrashedAt != null) throw Fault.Missing();
        string? path = null;
        string? staged = null;
        bool moved = false;
        try
        {
            store.Atomic(() =>
            {
                LockFiles(store, [id]);
                if (references.Any(r => r.InUse(store, id))) throw new Fault(ErrorCodes.FileReferenced);
                if (QueueRemoteDelete(store, row)) return true;
                store.Remove(row);
                path = storage.Resolve(store.Owner, row.StoredKey);
                staged = path + ".deleting";
                if (File.Exists(path))
                {
                    File.Move(path, staged);
                    moved = true;
                }
                return true;
            });
        }
        catch
        {
            if (moved) File.Move(staged!, path!);
            throw;
        }
        if (moved) File.Delete(staged!);
    }

    /// <summary>锁定本租户文件行，在关联和删除之间保持事务互斥。</summary>
    public static void LockFiles(Store store, long[] ids) => store.Db.Updateable<FileObject>()
        .SetColumns(f => f.Version == f.Version)
        .Where(f => f.TenantId == store.TenantId && ids.Contains(f.Id) && !f.IsDeleted).ExecuteCommand();

    /// <summary>按转交操作的数据范围提供最小选项。</summary>
    public TransferOptions TransferOptions()
    {
        var action = Action("file.transfer");
        access.Require(action);
        var users = Current.Rows<User>().Where(u => u.Status == 1);
        var orgs = Current.Rows<Organization>().Where(o => o.Status == 1);
        if (access.VisibleOrgs(action) is { } range)
        {
            var ids = range.ToArray();
            var self = access.IncludesSelf(action) ? access.User.Id : -1;
            users = users.Where(u => ids.Contains(u.OrgId) || u.Id == self);
            orgs = orgs.Where(o => ids.Contains(o.Id));
        }
        return new(users.OrderBy(u => u.Account).Select(u => new { u.Id, u.RealName, u.Account, u.OrgId })
            .ToList().Select(u => new TransferUser(u.Id, u.RealName, u.Account, u.OrgId)).ToList(),
            orgs.OrderBy(o => o.SortNo).Select(o => new { o.Id, o.Name, o.ParentId })
            .ToList().Select(o => new TransferOrg(o.Id, o.Name, o.ParentId)).ToList());
    }

    /// <summary>文件库报表沿用文件列表范围和私有文件规则，排除公告直传附件。</summary>
    public ISugarQueryable<FileObject> Library(bool trash)
    {
        access.Require("file.view");
        return Visible("file.view", trash).Where(f => f.BizType != "NOTICE_ATTACHMENT");
    }

    /// <summary>更新当前租户可维护的文件元数据。</summary>
    public FileObject Update(long id, FileMetadata input)
    {
        var row = PublicFile(id, "file.manage");
        if (input.BizType != null)
        {
            var type = PublicType(input.BizType);
            if (type != row.BizType && (type == "NOTICE_ATTACHMENT" || row.BizType == "NOTICE_ATTACHMENT")) throw Fault.Denied();
            row.BizType = type;
        }
        if (input.BizId != null) row.BizId = Optional(input.BizId, 64);
        if (input.Description != null) row.Description = Optional(input.Description, 500);
        if (input.Tags != null)
        {
            if (input.Tags.Length > 30) throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "tags"));
            row.Tags = input.Tags.Select(t => Required(t, 40)).Distinct().ToArray();
        }
        if (input.Visibility != null)
            row.Visibility = input.Visibility is "PRIVATE" or "ORG" or "SCOPE" ? input.Visibility : throw new Fault(ErrorCodes.FileVisibilityInvalid);
        return access.Current.Save(row, input.Version);
    }

    /// <summary>只识别本域可用的站点背景。</summary>
    public bool HasSiteBackground(long id, long owner) => Current.Owner == owner && Current.Rows<FileObject>()
        .Any(f => f.Id == id && f.BizType == "SITE_BACKGROUND" && f.BizId == owner.ToString() && f.TrashedAt == null);

    /// <summary>按域、用途和关联标识核准可匿名访问的站点图片。</summary>
    public async Task<(Stream Stream, string ContentType)> OpenSiteImage(Store store, long fileId, string kind, string owner, CancellationToken token)
    {
        var row = store.Get<FileObject>(fileId);
        if (kind is not ("SITE_BACKGROUND" or "SITE_LOGO") || row.BizType != kind ||
            row.BizId != owner || row.TrashedAt != null) throw Fault.Missing();
        return ((await Open(store, row, token, seek: true)).Stream, row.ContentType);
    }
}
