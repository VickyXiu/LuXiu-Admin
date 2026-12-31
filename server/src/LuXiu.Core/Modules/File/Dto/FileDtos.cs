/// <summary>文件关联的业务类型和标识。</summary>
/// <param name="BizType">关联业务类型。</param>
/// <param name="BizId">关联业务标识。</param>
/// <param name="Version">乐观锁版本号。</param>
/// <param name="Description">文件说明，空串清除。</param>
/// <param name="Tags">文件标签，空数组清除。</param>
/// <param name="Visibility">在授权范围内进一步限制可见性。</param>
public record FileMetadata(string? BizType, string? BizId, int? Version, string? Description = null, string[]? Tags = null, string? Visibility = null);

/// <summary>变更所有者或归属组织，至少指定一项。</summary>
public record FileTransfer(long? OwnerUserId, long? OrgId, int Version);

/// <summary>回收站批量操作，最多一百个文件。</summary>
public record FileSelection(long[] Ids);

/// <summary>上传前检查的字节限制、扩展名与预览列表。</summary>
public record FileLimits(int MaxFileBytes, string[] AllowedExtensions, string[] BlockedExtensions,
    string[] PreviewTypes, int RecycleDays);

/// <summary>上传的文件和业务归属。</summary>
/// <param name="File">上传文件。</param>
/// <param name="BizType">关联业务类型。</param>
/// <param name="BizId">关联业务标识。</param>
public record FileUpload(IFormFile File, string? BizType, string? BizId);

/// <summary>文件转交目标，仅包含启用且在授权范围内的账号和组织。</summary>
public record TransferOptions(List<TransferUser> Users, List<TransferOrg> Orgs);

/// <summary>可接收文件的账号。</summary>
public record TransferUser(long Id, string Name, string Username, long OrgId);

/// <summary>可接收文件的组织。</summary>
public record TransferOrg(long Id, string Name, long ParentId);
