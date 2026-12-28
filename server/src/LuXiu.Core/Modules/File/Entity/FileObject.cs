using System.Text.Json.Serialization;

namespace LuXiu.Core;

/// <summary>租户文件元数据和业务归属。</summary>
[SugarTable("sys_file_object")]
[SugarIndex("ix_file_purge", nameof(TenantId), OrderByType.Asc, nameof(PurgeAt), OrderByType.Asc, false)]
public sealed class FileObject : EntityBaseTenantOrg
{
    /// <summary>存储配置标识。</summary>
    [SugarColumn(ColumnName = "storage_config_id")]
    public long StorageConfigId { get; set; }
    /// <summary>上传时的文件名。</summary>
    [SugarColumn(ColumnName = "original_name", Length = 255)]
    public string OriginalName { get; set; } = "";
    /// <summary>存储对象键。</summary>
    [JsonIgnore, SugarColumn(ColumnName = "stored_key", Length = 512)]
    public string StoredKey { get; set; } = "";
    /// <summary>文件媒体类型。</summary>
    [SugarColumn(ColumnName = "content_type", Length = 128)]
    public string ContentType { get; set; } = "";
    /// <summary>文件字节数。</summary>
    [SugarColumn(ColumnName = "size_bytes")]
    public int SizeBytes { get; set; }
    /// <summary>文件的SHA-256摘要。</summary>
    [SugarColumn(ColumnName = "sha256", Length = 64)]
    public string Sha256 { get; set; } = "";
    /// <summary>关联业务类型。</summary>
    [SugarColumn(ColumnName = "biz_type", Length = 64)]
    public string BizType { get; set; } = "";
    /// <summary>关联业务标识。</summary>
    [SugarColumn(ColumnName = "biz_id", Length = 64)]
    public string BizId { get; set; } = "";
    /// <summary>文件所有者，旧记录沿用创建人</summary>
    [SugarColumn(ColumnName = "owner_user_id", IsNullable = true)]
    public long? OwnerUserId { get; set; }
    /// <summary>文件说明</summary>
    [SugarColumn(ColumnName = "description", IsNullable = true, Length = 500)]
    public string? Description { get; set; }
    /// <summary>标签集合</summary>
    [SugarColumn(ColumnName = "tags", IsNullable = true, ColumnDataType = "text", IsJson = true)]
    public string[]? Tags { get; set; }
    /// <summary>可见性 SCOPE、ORG 或 PRIVATE</summary>
    [SugarColumn(ColumnName = "visibility", IsNullable = true, Length = 16)]
    public string? Visibility { get; set; }
    /// <summary>移入回收站的时间</summary>
    [SugarColumn(ColumnName = "trashed_at", IsNullable = true)]
    public DateTime? TrashedAt { get; set; }
    /// <summary>按删除时保留期计算的清除时间</summary>
    [SugarColumn(ColumnName = "purge_at", IsNullable = true)]
    public DateTime? PurgeAt { get; set; }
    /// <summary>上传时按文件内容识别的预览格式</summary>
    [SugarColumn(ColumnName = "preview_type", IsNullable = true, Length = 64)]
    public string? PreviewType { get; set; }
    /// <summary>当前内容格式支持在线预览。</summary>
    [SugarColumn(IsIgnore = true)]
    public bool CanPreview { get; set; }
}
