using System.ComponentModel.DataAnnotations;

/// <summary>组织导入文件和导入类型。</summary>
/// <param name="Kind">导入类型。</param>
/// <param name="File">上传文件。</param>
public record ImportUpload(string Kind, IFormFile File)
{
    /// <summary>CREATE_ONLY 仅新增，UPSERT 允许更新。</summary>
    [Required] public string? Mode { get; init; }
}

/// <summary>批量导入限额及交付策略。</summary>
public record ImportLimits(int MaxRows, int MaxUploadBytes, string DeliveryMode);
